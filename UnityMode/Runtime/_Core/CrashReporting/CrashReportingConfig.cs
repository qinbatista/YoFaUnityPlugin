namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public sealed class CrashReportingConfig
    {
        public ServicePlatform Platform { get; }
        public CrashReportingProviderType ProviderType { get; }
        public ProviderSettings ProviderSettings { get; }
        public ServiceEnvironment Environment { get; }

        public CrashReportingConfig(ServicePlatform platform, CrashReportingProviderType providerType, ProviderSettings providerSettings, ServiceEnvironment environment)
        {
            Platform = platform;
            ProviderType = providerType;
            ProviderSettings = providerSettings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
            Environment = environment;
        }
    }
}
