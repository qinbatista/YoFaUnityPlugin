using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public static class RemoteConfigServices
    {
        private static readonly ProviderRegistry<RemoteConfigProviderType, IRemoteConfigService> Providers = new ProviderRegistry<RemoteConfigProviderType, IRemoteConfigService>();

        public static IRemoteConfigService Default { get; private set; } = new UninitializedRemoteConfigService();
        public static RemoteConfigProviderType CurrentProviderType { get; private set; } = RemoteConfigProviderType.None;

        public static void RegisterProvider(RemoteConfigProviderType providerType, Func<IRemoteConfigService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, RemoteConfigProviderType> providerByPlatform, IReadOnlyDictionary<ProviderTarget<RemoteConfigProviderType>, ProviderSettings> settingsByTarget, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServicePlatform platform = ServicePlatformResolver.Resolve();
            RemoteConfigProviderType providerType;
            if (providerByPlatform == null || !providerByPlatform.TryGetValue(platform, out providerType)) return ServiceResult.Failure(ServiceError.Configuration, "No Remote Config provider is configured for " + platform + ".");

            ProviderSettings settings;
            if (settingsByTarget == null || !settingsByTarget.TryGetValue(new ProviderTarget<RemoteConfigProviderType>(platform, providerType), out settings)) settings = ProviderSettings.Empty;

            ProviderRegistryBootstrap.EnsureRegistered();
            IRemoteConfigService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Remote Config provider " + providerType + " is not compiled for " + platform + ".");

            ServiceResult result = await provider.InitializeAsync(new RemoteConfigConfig(platform, providerType, settings), cancellationToken);
            if (!result.Succeeded)
            {
                await provider.ShutdownAsync();
                Default = new UninitializedRemoteConfigService();
                CurrentProviderType = RemoteConfigProviderType.None;
                return result;
            }

            Default = provider;
            CurrentProviderType = providerType;
            return result;
        }

        public static async Task ShutdownAsync()
        {
            IRemoteConfigService provider = Default;
            Default = new UninitializedRemoteConfigService();
            CurrentProviderType = RemoteConfigProviderType.None;
            await provider.ShutdownAsync();
        }

        private sealed class UninitializedRemoteConfigService : IRemoteConfigService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;

            public Task<ServiceResult> InitializeAsync(RemoteConfigConfig config, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use RemoteConfigServices.InitializeAsync before fetching settings."));
            }

            public Task<RemoteConfigFetchResult> FetchAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(RemoteConfigFetchResult.Failure(ServiceError.NotInitialized, "Remote Config is not initialized."));
            }

            public Task ShutdownAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
