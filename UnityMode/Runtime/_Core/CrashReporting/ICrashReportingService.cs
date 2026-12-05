using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public interface ICrashReportingService
    {
        ServiceStatus Status { get; }
        CrashReportingCapabilities Capabilities { get; }
        Task<ServiceResult> InitializeAsync(CrashReportingConfig config, CancellationToken cancellationToken = default(CancellationToken));
        void Report(CrashReport report);
        Task ShutdownAsync();
    }
}
