using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    public abstract class AnalyticsServiceBase : IAnalyticsService, IAnalyticsEventService
    {
        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;

        public virtual Task<ServiceResult> InitializeAsync(AnalyticsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(ServiceResult.Failure(ServiceError.Cancelled, "Analytics initialization was cancelled."));

            Status = ServiceStatus.Initializing;
            ServiceResult validation = ValidateConfiguration(config);
            Status = validation.Succeeded ? ServiceStatus.Ready : ServiceStatus.Failed;
            return Task.FromResult(validation);
        }

        public abstract void Track(string eventName);

        public virtual ServiceResult RecordEvent(AnalyticsEventData eventData)
        {
            if (eventData == null) return ServiceResult.Failure(ServiceError.Configuration, "Analytics event data is required.");
            if (Status != ServiceStatus.Ready) return ServiceResult.Failure(Status == ServiceStatus.Disabled ? ServiceError.Disabled : ServiceError.NotInitialized, "Analytics is not ready to record events.");
            if (eventData.Parameters.Count != 0) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "This Analytics adapter does not support event parameters.");
            Track(eventData.EventName);
            return ServiceResult.Success("Named event handed to the legacy local adapter; delivery is unverified.");
        }

        public virtual ServiceResult RequestFlush()
        {
            return ServiceResult.Failure(ServiceError.ProviderUnavailable, "This Analytics adapter has no explicit flush capability.");
        }

        public virtual ServiceResult SetConsent(bool consentGranted)
        {
            return ServiceResult.Success();
        }

        public virtual Task ResetForTestsAsync()
        {
            Status = ServiceStatus.Uninitialized;
            return Task.CompletedTask;
        }

        protected virtual ServiceResult ValidateConfiguration(AnalyticsConfig config)
        {
            return config == null ? ServiceResult.Failure(ServiceError.Configuration, "Analytics configuration is required.") : ServiceResult.Success();
        }
    }
}
