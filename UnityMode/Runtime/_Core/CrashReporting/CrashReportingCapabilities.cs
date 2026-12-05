namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public sealed class CrashReportingCapabilities
    {
        public bool SupportsBreadcrumbs { get; }
        public bool SupportsUserContext { get; }

        public CrashReportingCapabilities(bool supportsBreadcrumbs, bool supportsUserContext)
        {
            SupportsBreadcrumbs = supportsBreadcrumbs;
            SupportsUserContext = supportsUserContext;
        }
    }
}
