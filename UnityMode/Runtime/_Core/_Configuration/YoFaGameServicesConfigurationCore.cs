using System;
using System.Collections.Generic;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    public static class YoFaGameServicesConfigurationCore
    {
        public const string TestProfileEnvironmentVariable = "YOFA_GAMESERVICES_PROFILE";
        public const string AppleCloudServicesTestProfileName = "apple-cloud-services-test";
        public const string AppleCloudServicesSimulatorSdkEnvironmentVariable = "YOFA_AUTH_CLOUD_TEST_IOS_SDK";
        private const string DistributionChannelEnvironmentVariable = "YOFA_GAMESERVICES_DISTRIBUTION_CHANNEL";
        private static YoFaGameServicesProjectConfiguration ProjectConfiguration => YoFaGameServicesProjectConfiguration.LoadRequired();

        public static ServiceDistributionChannel DistributionChannel => ProjectConfiguration.DistributionChannel;

        public static ServicePlatform ResolvePlatform(ServiceBuildTarget buildTarget)
        {
            switch (buildTarget)
            {
                case ServiceBuildTarget.Editor: return ServicePlatform.Editor;
                case ServiceBuildTarget.IOS: return ServicePlatform.IOSAppStore;
                case ServiceBuildTarget.Android: return ResolveAndroidPlatform();
                case ServiceBuildTarget.StandaloneWindows: return ResolveStandalonePlatform(ServicePlatform.WindowsSteam, ServicePlatform.WindowsStandalone);
                case ServiceBuildTarget.StandaloneMac: return ResolveStandalonePlatform(ServicePlatform.MacSteam, ServicePlatform.MacStandalone);
                case ServiceBuildTarget.StandaloneLinux: return ResolveStandalonePlatform(ServicePlatform.LinuxSteam, ServicePlatform.LinuxStandalone);
                case ServiceBuildTarget.WebGL: return ServicePlatform.WebGL;
                default: return ServicePlatform.Custom;
            }
        }

        public static void ConfigurePlatform()
        {
            ServicePlatformResolver.Configure(YoFaGameServicesCore.PlatformSettings);
        }

        public static bool TryParseProvider<TProvider>(string providerName, out TProvider providerType) where TProvider : struct
        {
            return Enum.TryParse(providerName, false, out providerType) && Enum.IsDefined(typeof(TProvider), providerType);
        }

        public static bool TryCreateProviderMap<TProvider>(GameServiceModule module, out IReadOnlyDictionary<ServicePlatform, TProvider> providers, out string error) where TProvider : struct
        {
            Dictionary<ServicePlatform, TProvider> providerMap = new Dictionary<ServicePlatform, TProvider>();
            YoFaGameServicesChannel channel = ProjectConfiguration.GetChannel(module);
            if (channel != YoFaGameServicesChannel.Unity)
            {
                providers = providerMap;
                error = module + " does not support the configured " + channel + " channel.";
                return false;
            }

            foreach (YoFaGameServicesPlatformConfiguration platform in ProjectConfiguration.Platforms)
            {
                TProvider providerType;
                if (!TryParseProvider(platform.GetProviderName(module), out providerType))
                {
                    providers = providerMap;
                    error = "Unknown " + module + " provider '" + platform.GetProviderName(module) + "' for " + platform.Platform + ".";
                    return false;
                }

                providerMap[platform.Platform] = providerType;
            }

            providers = providerMap;
            error = string.Empty;
            return true;
        }

        public static bool TryGetProviderSelection<TProvider>(IReadOnlyDictionary<ServicePlatform, TProvider> providerByPlatform, IReadOnlyDictionary<ProviderTarget<TProvider>, ProviderSettings> settingsByTarget, ServicePlatform platform, Func<TProvider, ProviderBuildDefinition> getDefinition, out ProviderBuildSelection selection) where TProvider : struct
        {
            TProvider providerType;
            if (!providerByPlatform.TryGetValue(platform, out providerType))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            ProviderSettings settings;
            if (!settingsByTarget.TryGetValue(new ProviderTarget<TProvider>(platform, providerType), out settings)) settings = ProviderSettings.Empty;
            selection = new ProviderBuildSelection(getDefinition(providerType), settings);
            return true;
        }

        public static bool TryGetProviderSelection<TProvider>(IReadOnlyDictionary<ServicePlatform, TProvider> providerByPlatform, ServicePlatform platform, Func<TProvider, ProviderBuildDefinition> getDefinition, out ProviderBuildSelection selection) where TProvider : struct
        {
            TProvider providerType;
            if (!providerByPlatform.TryGetValue(platform, out providerType))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            selection = new ProviderBuildSelection(getDefinition(providerType), ProviderSettings.Empty);
            return true;
        }

        public static bool IsAppleCloudServicesSimulatorProfile(ServicePlatform platform)
        {
            if (platform != ServicePlatform.IOSAppStore) return false;
            string profile = Environment.GetEnvironmentVariable(TestProfileEnvironmentVariable);
            if (!string.Equals(profile, AppleCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return false;
            string configuredSdk = Environment.GetEnvironmentVariable(AppleCloudServicesSimulatorSdkEnvironmentVariable);
            return string.Equals(configuredSdk, "simulator", StringComparison.OrdinalIgnoreCase);
        }

        private static ServicePlatform ResolveAndroidPlatform()
        {
            switch (DistributionChannel)
            {
                case ServiceDistributionChannel.Amazon: return ServicePlatform.AndroidAmazon;
                case ServiceDistributionChannel.Default:
                case ServiceDistributionChannel.GooglePlay: return ServicePlatform.AndroidGooglePlay;
                default: return ServicePlatform.AndroidOther;
            }
        }

        private static ServiceDistributionChannel ResolveStandaloneDistributionChannel()
        {
#if UNITY_EDITOR
            string commandLineChannel = Environment.GetEnvironmentVariable(DistributionChannelEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(commandLineChannel))
            {
                if (string.Equals(commandLineChannel, "steam", StringComparison.OrdinalIgnoreCase)) return ServiceDistributionChannel.Steam;
                throw new InvalidOperationException(DistributionChannelEnvironmentVariable + " supports only the disposable command-line value 'steam'.");
            }
#endif
            return DistributionChannel;
        }

        private static ServicePlatform ResolveStandalonePlatform(ServicePlatform steamPlatform, ServicePlatform standalonePlatform)
        {
            return ResolveStandaloneDistributionChannel() == ServiceDistributionChannel.Steam ? steamPlatform : standalonePlatform;
        }
    }
}
