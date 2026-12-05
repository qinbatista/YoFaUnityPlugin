using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public static class AdsServices
    {
        private static readonly ProviderRegistry<AdsProviderType, IAdsService> Providers = new ProviderRegistry<AdsProviderType, IAdsService>();

        public static IAdsService Default { get; private set; } = new UninitializedAdsService();
        public static AdsProviderType CurrentProviderType { get; private set; } = AdsProviderType.None;

        public static void RegisterProvider(AdsProviderType providerType, Func<IAdsService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, AdsProviderType> providerByPlatform, IReadOnlyDictionary<ProviderTarget<AdsProviderType>, ProviderSettings> settingsByTarget, IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, string>> placementIds, IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>> placementFormats, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServicePlatform platform = ServicePlatformResolver.Resolve();
            AdsProviderType providerType;
            if (providerByPlatform == null || !providerByPlatform.TryGetValue(platform, out providerType)) return ServiceResult.Failure(ServiceError.Configuration, "No ads provider is configured for " + platform + ".");

            ProviderTarget<AdsProviderType> target = new ProviderTarget<AdsProviderType>(platform, providerType);
            ProviderSettings settings;
            if (settingsByTarget == null || !settingsByTarget.TryGetValue(target, out settings)) settings = ProviderSettings.Empty;

            ProviderRegistryBootstrap.EnsureRegistered();
            IAdsService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Ads provider " + providerType + " is not compiled for " + platform + ".");

            ServiceResult result = await provider.InitializeAsync(new AdsConfig(platform, providerType, settings, placementIds, placementFormats), cancellationToken);
            if (!result.Succeeded)
            {
                await provider.ShutdownAsync();
                Default = new UninitializedAdsService();
                CurrentProviderType = AdsProviderType.None;
                return result;
            }

            Default = provider;
            CurrentProviderType = providerType;
            return result;
        }

        public static async Task ShutdownAsync()
        {
            IAdsService provider = Default;
            Default = new UninitializedAdsService();
            CurrentProviderType = AdsProviderType.None;
            await provider.ShutdownAsync();
        }

        private sealed class UninitializedAdsService : IAdsService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;
            public AdsCapabilities Capabilities { get; } = new AdsCapabilities(false, false, false, false);

            public Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use AdsServices.InitializeAsync before showing ads."));
            }

            public Task<AdShowResult> ShowAsync(string canonicalPlacementId, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(AdShowResult.Failure(canonicalPlacementId, ServiceError.NotInitialized, "Ads are not initialized."));
            }

            public Task ShutdownAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
