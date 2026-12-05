using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics.Providers.Fake
{
    public sealed class FakeAnalyticsProvider : AnalyticsServiceBase
    {
        private readonly List<string> _events = new List<string>();
        private readonly List<AnalyticsEventData> _recordedEvents = new List<AnalyticsEventData>();
        private bool _consentGranted = true;

        public IReadOnlyList<string> Events => _events;
        public IReadOnlyList<AnalyticsEventData> RecordedEvents => _recordedEvents.AsReadOnly();
        public int FlushRequestCount { get; private set; }

        public override void Track(string eventName)
        {
            if (Status == ServiceStatus.Ready && !string.IsNullOrWhiteSpace(eventName)) RecordEvent(new AnalyticsEventData(eventName));
        }

        public override ServiceResult RecordEvent(AnalyticsEventData eventData)
        {
            if (eventData == null) return ServiceResult.Failure(ServiceError.Configuration, "Analytics event data is required.");
            if (Status != ServiceStatus.Ready) return ServiceResult.Failure(ServiceError.NotInitialized, "Fake Analytics is not initialized.");
            if (!_consentGranted) return ServiceResult.Failure(ServiceError.Disabled, "Fake Analytics consent is not granted.");
            _events.Add(eventData.EventName);
            _recordedEvents.Add(eventData);
            return ServiceResult.Success("Fake event recorded in memory only; no provider delivery.");
        }

        public override ServiceResult RequestFlush()
        {
            if (Status != ServiceStatus.Ready) return ServiceResult.Failure(ServiceError.NotInitialized, "Fake Analytics is not initialized.");
            if (!_consentGranted) return ServiceResult.Failure(ServiceError.Disabled, "Fake Analytics consent is not granted.");
            FlushRequestCount++;
            return ServiceResult.Success("Fake flush observed in memory only; no provider delivery.");
        }

        public override ServiceResult SetConsent(bool consentGranted)
        {
            _consentGranted = consentGranted;
            return ServiceResult.Success();
        }
    }

    public sealed class FakeAnalyticsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AnalyticsServices.RegisterProvider(AnalyticsProviderType.Fake, () => new FakeAnalyticsProvider());
        }
    }
}
