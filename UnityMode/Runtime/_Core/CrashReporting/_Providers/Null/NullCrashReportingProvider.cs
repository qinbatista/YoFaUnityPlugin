using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting.Providers.Null
{
    public sealed class NullCrashReportingProvider : CrashReportingServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(CrashReportingConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("Crash Reporting is explicitly disabled."));
        }

        public override void Report(CrashReport report)
        {
        }
    }

    public sealed class NullCrashReportingProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CrashReportingServices.RegisterProvider(CrashReportingProviderType.None, () => new NullCrashReportingProvider());
        }
    }
}
