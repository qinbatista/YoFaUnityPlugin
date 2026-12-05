using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    public static class AnalyticsProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("Analytics", "None", "", "", "YoFaGameServices.Core.Analytics.Null", true),
            new ProviderBuildDefinition("Analytics", "Fake", "", "", "YoFaGameServices.Core.Analytics.Fake", true),
            new ProviderBuildDefinition("Analytics", "UnityAnalytics", "GS_ANALYTICS_UNITY", "com.unity.services.analytics", "YoFaGameServices.Core.Analytics.UnityAnalytics", true, ServicePlatform.Editor, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther, ServicePlatform.WindowsSteam, ServicePlatform.MacSteam, ServicePlatform.LinuxSteam, ServicePlatform.WindowsStandalone, ServicePlatform.MacStandalone, ServicePlatform.LinuxStandalone, ServicePlatform.WebGL),
            new ProviderBuildDefinition("Analytics", "GameAnalytics", "GS_ANALYTICS_GAMEANALYTICS", "com.gameanalytics.sdk.unity", "YoFaGameServices.Core.Analytics.GameAnalytics", false, ServicePlatform.AndroidGooglePlay, ServicePlatform.AndroidAmazon, ServicePlatform.AndroidOther),
            new ProviderBuildDefinition("Analytics", "Custom", "GS_ANALYTICS_CUSTOM", "", "", false)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(AnalyticsProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
