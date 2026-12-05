using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public static class RemoteConfigProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("RemoteConfig", "None", "", "", "YoFaGameServices.Core.RemoteConfig.Null", true),
            new ProviderBuildDefinition("RemoteConfig", "Fake", "", "", "YoFaGameServices.Core.RemoteConfig.Fake", true),
            new ProviderBuildDefinition("RemoteConfig", "UnityRemoteConfig", "GS_REMOTECONFIG_UNITY", "com.unity.remote-config", "YoFaGameServices.Core.RemoteConfig.UnityRemoteConfig", true, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther, ServicePlatform.WindowsSteam, ServicePlatform.MacSteam, ServicePlatform.LinuxSteam, ServicePlatform.WindowsStandalone, ServicePlatform.MacStandalone, ServicePlatform.LinuxStandalone, ServicePlatform.WebGL),
            new ProviderBuildDefinition("RemoteConfig", "Custom", "GS_REMOTECONFIG_CUSTOM", "", "", false)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(RemoteConfigProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
