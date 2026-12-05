using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting.Providers.Fake
{
    public sealed class FakeCrashReportingProvider : CrashReportingServiceBase
    {
        private readonly List<CrashReport> _reports = new List<CrashReport>();

        public override CrashReportingCapabilities Capabilities { get; } = new CrashReportingCapabilities(true, true);
        public IReadOnlyList<CrashReport> Reports => _reports;

        public override void Report(CrashReport report)
        {
            if (Status == ServiceStatus.Ready && report != null) _reports.Add(report);
        }
    }

    public sealed class FakeCrashReportingProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CrashReportingServices.RegisterProvider(CrashReportingProviderType.Fake, () => new FakeCrashReportingProvider());
        }
    }
}
