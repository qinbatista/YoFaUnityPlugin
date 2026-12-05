using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public static class CloudSaveProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("CloudSave", "None", "", "", "YoFaGameServices.Core.CloudSave.Null", true),
            new ProviderBuildDefinition("CloudSave", "Fake", "", "", "YoFaGameServices.Core.CloudSave.Fake", true),
            new ProviderBuildDefinition("CloudSave", "UnityCloudSave", "GS_CLOUDSAVE_UNITY", "com.unity.services.cloudsave", "YoFaGameServices.Core.CloudSave.UnityCloudSave", true, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther, ServicePlatform.WindowsStandalone, ServicePlatform.MacStandalone, ServicePlatform.LinuxStandalone),
            new ProviderBuildDefinition("CloudSave", "SteamCloud", "GS_CLOUDSAVE_STEAM", "com.steamworks.net", "YoFaGameServices.Core.CloudSave.SteamCloud", false, ServicePlatform.WindowsSteam, ServicePlatform.MacSteam, ServicePlatform.LinuxSteam),
            new ProviderBuildDefinition("CloudSave", "AppleCloud", "GS_CLOUDSAVE_APPLE", "com.apple.cloudkit", "YoFaGameServices.Core.CloudSave.AppleCloud", false, ServicePlatform.IOSAppStore),
            new ProviderBuildDefinition("CloudSave", "Custom", "GS_CLOUDSAVE_CUSTOM", "", "", false)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(CloudSaveProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
