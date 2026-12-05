namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public sealed class RemoteConfigConfig
    {
        public ServicePlatform Platform { get; }
        public RemoteConfigProviderType ProviderType { get; }
        public ProviderSettings ProviderSettings { get; }

        public RemoteConfigConfig(ServicePlatform platform, RemoteConfigProviderType providerType, ProviderSettings providerSettings)
        {
            Platform = platform;
            ProviderType = providerType;
            ProviderSettings = providerSettings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
        }
    }
}

