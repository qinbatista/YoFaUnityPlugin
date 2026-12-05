namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public sealed class CloudSaveConfig
    {
        public ServicePlatform Platform { get; }
        public CloudSaveProviderType ProviderType { get; }
        public ProviderSettings ProviderSettings { get; }
        public int TimeoutMilliseconds { get; }
        public int RetryCount { get; }

        public CloudSaveConfig(ServicePlatform platform, CloudSaveProviderType providerType, ProviderSettings providerSettings, int timeoutMilliseconds = 30000, int retryCount = 1)
        {
            Platform = platform;
            ProviderType = providerType;
            ProviderSettings = providerSettings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
            TimeoutMilliseconds = timeoutMilliseconds;
            RetryCount = retryCount;
        }
    }
}
