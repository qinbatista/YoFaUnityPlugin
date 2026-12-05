namespace YoFaUnityPlugin.YoFaGameServices
{
    public enum ServiceEnvironment
    {
        Development,
        Staging,
        Production,
        Test
    }

    /// <summary>
    /// Game-owned runtime inputs for the single platform resolver.
    /// Build profiles configure the distribution channel; editor tests may set an override.
    /// </summary>
    public sealed class ServicePlatformSettings
    {
        public ServiceEnvironment Environment { get; }
        public ServiceDistributionChannel DistributionChannel { get; }
        public ServicePlatform? EditorOverride { get; }

        public ServicePlatformSettings(ServiceEnvironment environment, ServiceDistributionChannel distributionChannel, ServicePlatform? editorOverride = null)
        {
            Environment = environment;
            DistributionChannel = distributionChannel;
            EditorOverride = editorOverride;
        }
    }
}
