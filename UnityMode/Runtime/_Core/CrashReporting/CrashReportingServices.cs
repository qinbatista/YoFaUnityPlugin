using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public static class CrashReportingServices
    {
        private static readonly ProviderRegistry<CrashReportingProviderType, ICrashReportingService> Providers = new ProviderRegistry<CrashReportingProviderType, ICrashReportingService>();

        public static ICrashReportingService Default { get; private set; } = new UninitializedCrashReportingService();

        public static void RegisterProvider(CrashReportingProviderType providerType, Func<ICrashReportingService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, CrashReportingProviderType> providerByPlatform, IReadOnlyDictionary<ProviderTarget<CrashReportingProviderType>, ProviderSettings> settingsByTarget, ServiceEnvironment environment, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServicePlatform platform = ServicePlatformResolver.Resolve();
            CrashReportingProviderType providerType;
            if (providerByPlatform == null || !providerByPlatform.TryGetValue(platform, out providerType)) return ServiceResult.Failure(ServiceError.Configuration, "No Crash Reporting provider is configured for " + platform + ".");

            ProviderTarget<CrashReportingProviderType> target = new ProviderTarget<CrashReportingProviderType>(platform, providerType);
            ProviderSettings settings;
            if (settingsByTarget == null || !settingsByTarget.TryGetValue(target, out settings)) settings = ProviderSettings.Empty;

            ProviderRegistryBootstrap.EnsureRegistered();
            ICrashReportingService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Crash Reporting provider " + providerType + " is not compiled for " + platform + ".");

            ServiceResult result = await provider.InitializeAsync(new CrashReportingConfig(platform, providerType, settings, environment), cancellationToken);
            if (!result.Succeeded)
            {
                await provider.ShutdownAsync();
                Default = new UninitializedCrashReportingService();
                return result;
            }

            Default = provider;
            return result;
        }

        public static async Task ShutdownAsync()
        {
            ICrashReportingService provider = Default;
            Default = new UninitializedCrashReportingService();
            await provider.ShutdownAsync();
        }

        private sealed class UninitializedCrashReportingService : ICrashReportingService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;
            public CrashReportingCapabilities Capabilities { get; } = new CrashReportingCapabilities(false, false);

            public Task<ServiceResult> InitializeAsync(CrashReportingConfig config, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use CrashReportingServices.InitializeAsync before reporting."));
            }

            public void Report(CrashReport report)
            {
            }

            public Task ShutdownAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
