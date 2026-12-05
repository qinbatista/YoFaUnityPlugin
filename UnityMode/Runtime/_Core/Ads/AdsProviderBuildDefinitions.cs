using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public static class AdsProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("Ads", "None", "", "", "YoFaGameServices.Core.Ads.Null", true),
            new ProviderBuildDefinition("Ads", "Fake", "", "", "YoFaGameServices.Core.Ads.Fake", true),
            new ProviderBuildDefinition("Ads", "UnityAds", "GS_ADS_UNITY", "com.unity.ads", "YoFaGameServices.Core.Ads.UnityAds", true, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther),
            new ProviderBuildDefinition("Ads", "LevelPlay", "GS_ADS_LEVELPLAY", "com.unity.services.levelplay", "YoFaGameServices.Core.Ads.LevelPlay", true, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther, ServicePlatform.IOSAppStore),
            new ProviderBuildDefinition("Ads", "AdMob", "GS_ADS_ADMOB", "com.google.ads.mobile", "", false, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther),
            new ProviderBuildDefinition("Ads", "Custom", "GS_ADS_CUSTOM", "", "YoFaGameServices.Core.Ads.Custom", true)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(AdsProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
