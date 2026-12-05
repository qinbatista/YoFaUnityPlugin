using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    /// <summary>Neutral analytics provider contract. SDK event types stay inside provider adapters.</summary>
    public interface IAnalyticsService
    {
        ServiceStatus Status { get; }
        Task<ServiceResult> InitializeAsync(AnalyticsConfig config, CancellationToken cancellationToken = default(CancellationToken));
        void Track(string eventName);
        ServiceResult SetConsent(bool consentGranted);
        Task ResetForTestsAsync();
    }

    /// <summary>Optional payload/flush capability. Success acknowledges local dispatch, never transport or Cloud ingestion.</summary>
    public interface IAnalyticsEventService
    {
        ServiceResult RecordEvent(AnalyticsEventData eventData);
        ServiceResult RequestFlush();
    }

    /// <summary>Requests the provider's durable privacy deletion without granting collection consent.</summary>
    public interface IAnalyticsDataDeletionService
    {
        Task<ServiceResult> RequestDataDeletionAsync();
    }
}
