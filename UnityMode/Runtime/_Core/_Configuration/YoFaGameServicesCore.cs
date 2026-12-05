using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    public static class YoFaGameServicesCore
    {
        public static ServiceEnvironment Environment => YoFaGameServicesProjectConfiguration.LoadRequired().RuntimeEnvironment;
        public static ServicePlatformSettings PlatformSettings => new ServicePlatformSettings(Environment, YoFaGameServicesConfigurationCore.DistributionChannel);
    }
}
