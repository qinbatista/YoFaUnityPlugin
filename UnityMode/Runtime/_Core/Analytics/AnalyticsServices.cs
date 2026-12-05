using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    public static class AnalyticsServices
    {
        private static readonly ProviderRegistry<AnalyticsProviderType, IAnalyticsService> Providers = new ProviderRegistry<AnalyticsProviderType, IAnalyticsService>();

        public static IAnalyticsService Default { get; private set; } = new UninitializedAnalyticsService();
        public static AnalyticsProviderType CurrentProviderType { get; private set; } = AnalyticsProviderType.None;

        public static void RegisterProvider(AnalyticsProviderType providerType, Func<IAnalyticsService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(AnalyticsProviderType providerType, ProviderSettings settings, ServiceEnvironment environment, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (CurrentProviderType != AnalyticsProviderType.None) return CurrentProviderType == providerType ? ServiceResult.Success() : ServiceResult.Failure(ServiceError.Configuration, "Analytics is already initialized with " + CurrentProviderType + ".");

            ProviderRegistryBootstrap.EnsureRegistered();
            IAnalyticsService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Analytics provider " + providerType + " is not compiled or linked.");

            ServiceResult result = await provider.InitializeAsync(new AnalyticsConfig(providerType, settings, environment), cancellationToken);
            if (!result.Succeeded)
            {
                await provider.ResetForTestsAsync();
                return result;
            }

            Default = provider;
            CurrentProviderType = providerType;
            return result;
        }

        public static async Task<ServiceResult> RequestDataDeletionAsync(AnalyticsProviderType providerType)
        {
            ProviderRegistryBootstrap.EnsureRegistered();
            IAnalyticsService provider = Default;
            if (CurrentProviderType != providerType && !Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The selected Analytics privacy provider is unavailable.");
            IAnalyticsDataDeletionService deletion = provider as IAnalyticsDataDeletionService;
            if (deletion == null) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The Analytics provider has no data deletion capability.");
            return await deletion.RequestDataDeletionAsync();
        }

        /// <summary>Test-only static provider reset. Game-facing Analytics controllers intentionally never call this.</summary>
        public static async Task ResetForTestsAsync()
        {
            IAnalyticsService provider = Default;
            Default = new UninitializedAnalyticsService();
            CurrentProviderType = AnalyticsProviderType.None;
            await provider.ResetForTestsAsync();
        }

        private sealed class UninitializedAnalyticsService : IAnalyticsService, IAnalyticsEventService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;

            public Task<ServiceResult> InitializeAsync(AnalyticsConfig config, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use AnalyticsServices.InitializeAsync before tracking events."));
            }

            public void Track(string eventName)
            {
            }

            public ServiceResult RecordEvent(AnalyticsEventData eventData)
            {
                return ServiceResult.Failure(ServiceError.NotInitialized, "Analytics must be initialized before recording events.");
            }

            public ServiceResult RequestFlush()
            {
                return ServiceResult.Failure(ServiceError.NotInitialized, "Analytics must be initialized before requesting a flush.");
            }

            public ServiceResult SetConsent(bool consentGranted)
            {
                return ServiceResult.Success();
            }

            public Task ResetForTestsAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
