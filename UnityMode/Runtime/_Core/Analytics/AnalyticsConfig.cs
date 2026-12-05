namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    public sealed class AnalyticsConfig
    {
        public AnalyticsProviderType ProviderType { get; }
        public ProviderSettings ProviderSettings { get; }
        public ServiceEnvironment Environment { get; }

        public AnalyticsConfig(AnalyticsProviderType providerType, ProviderSettings providerSettings, ServiceEnvironment environment)
        {
            ProviderType = providerType;
            ProviderSettings = providerSettings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
            Environment = environment;
        }
    }
}
