using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices
{
    /// <summary>
    /// The only runtime platform/channel resolver. Build symbols and game-owned settings feed it;
    /// feature modules and gameplay consume its resolved ServicePlatform value.
    /// </summary>
    public static class ServicePlatformResolver
    {
        private static ServicePlatformSettings _settings = new ServicePlatformSettings(ServiceEnvironment.Development, ServiceDistributionChannel.Default);

        public static void Configure(ServicePlatformSettings settings)
        {
            _settings = settings ?? new ServicePlatformSettings(ServiceEnvironment.Development, ServiceDistributionChannel.Default);
        }

        public static ServicePlatform Resolve()
        {
#if UNITY_EDITOR
            if (_settings.EditorOverride.HasValue) return _settings.EditorOverride.Value;
            return ServicePlatform.Editor;
#elif UNITY_IOS
            return ServicePlatform.IOSAppStore;
#elif UNITY_ANDROID
            switch (ResolveDistributionChannel())
            {
                case ServiceDistributionChannel.Amazon:
                    return ServicePlatform.AndroidAmazon;
                case ServiceDistributionChannel.GooglePlay:
                case ServiceDistributionChannel.Default:
                    return ServicePlatform.AndroidGooglePlay;
                default:
                    return ServicePlatform.AndroidOther;
            }
#elif UNITY_STANDALONE_WIN
            return ResolveDistributionChannel() == ServiceDistributionChannel.Steam ? ServicePlatform.WindowsSteam : ServicePlatform.WindowsStandalone;
#elif UNITY_STANDALONE_OSX
            return ResolveDistributionChannel() == ServiceDistributionChannel.Steam ? ServicePlatform.MacSteam : ServicePlatform.MacStandalone;
#elif UNITY_STANDALONE_LINUX
            return ResolveDistributionChannel() == ServiceDistributionChannel.Steam ? ServicePlatform.LinuxSteam : ServicePlatform.LinuxStandalone;
#elif UNITY_WEBGL
            return ServicePlatform.WebGL;
#else
            return ServicePlatform.Custom;
#endif
        }

        private static ServiceDistributionChannel ResolveDistributionChannel()
        {
#if GS_CHANNEL_APPSTORE
            return ServiceDistributionChannel.AppleAppStore;
#elif GS_CHANNEL_GOOGLEPLAY
            return ServiceDistributionChannel.GooglePlay;
#elif GS_CHANNEL_AMAZON
            return ServiceDistributionChannel.Amazon;
#elif GS_CHANNEL_STEAM
            return ServiceDistributionChannel.Steam;
#elif GS_CHANNEL_STANDALONE
            return ServiceDistributionChannel.Standalone;
#elif GS_CHANNEL_OTHER
            return ServiceDistributionChannel.Other;
#else
            return _settings.DistributionChannel;
#endif
        }
    }

    public static class ServicePlatformBuildDefines
    {
        private static readonly IReadOnlyList<string> ChannelDefines = new[]
        {
            "GS_CHANNEL_APPSTORE",
            "GS_CHANNEL_GOOGLEPLAY",
            "GS_CHANNEL_AMAZON",
            "GS_CHANNEL_STEAM",
            "GS_CHANNEL_STANDALONE",
            "GS_CHANNEL_OTHER"
        };

        public static IReadOnlyList<string> All => ChannelDefines;

        public static string Get(ServicePlatform platform)
        {
            switch (platform)
            {
                case ServicePlatform.IOSAppStore:
                    return "GS_CHANNEL_APPSTORE";
                case ServicePlatform.AndroidGooglePlay:
                    return "GS_CHANNEL_GOOGLEPLAY";
                case ServicePlatform.AndroidAmazon:
                    return "GS_CHANNEL_AMAZON";
                case ServicePlatform.WindowsSteam:
                case ServicePlatform.MacSteam:
                case ServicePlatform.LinuxSteam:
                    return "GS_CHANNEL_STEAM";
                case ServicePlatform.WindowsStandalone:
                case ServicePlatform.MacStandalone:
                case ServicePlatform.LinuxStandalone:
                    return "GS_CHANNEL_STANDALONE";
                case ServicePlatform.AndroidOther:
                case ServicePlatform.Custom:
                    return "GS_CHANNEL_OTHER";
                default:
                    return "";
            }
        }
    }
}
