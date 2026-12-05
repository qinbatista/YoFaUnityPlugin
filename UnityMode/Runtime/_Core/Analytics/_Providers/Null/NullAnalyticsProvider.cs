using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics.Providers.Null
{
    public sealed class NullAnalyticsProvider : AnalyticsServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(AnalyticsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("Analytics is explicitly disabled."));
        }

        public override void Track(string eventName)
        {
        }

        public override ServiceResult RecordEvent(AnalyticsEventData eventData)
        {
            return ServiceResult.Failure(ServiceError.Disabled, "Analytics is explicitly disabled.");
        }

        public override ServiceResult RequestFlush()
        {
            return ServiceResult.Failure(ServiceError.Disabled, "Analytics is explicitly disabled.");
        }

    }

    public sealed class NullAnalyticsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AnalyticsServices.RegisterProvider(AnalyticsProviderType.None, () => new NullAnalyticsProvider());
        }
    }
}
