using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public abstract class CrashReportingServiceBase : ICrashReportingService
    {
        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;
        public virtual CrashReportingCapabilities Capabilities { get; } = new CrashReportingCapabilities(false, false);

        public virtual Task<ServiceResult> InitializeAsync(CrashReportingConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(ServiceResult.Failure(ServiceError.Cancelled, "Crash Reporting initialization was cancelled."));
            if (config == null) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Crash Reporting configuration is required."));
            Status = ServiceStatus.Ready;
            return Task.FromResult(ServiceResult.Success());
        }

        public abstract void Report(CrashReport report);

        public virtual Task ShutdownAsync()
        {
            Status = ServiceStatus.Uninitialized;
            return Task.CompletedTask;
        }
    }
}
