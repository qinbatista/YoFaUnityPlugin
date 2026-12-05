using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public static class InAppPurchaseProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("IAP", "None", "", "", "YoFaGameServices.Core.IAP.Null", true),
            new ProviderBuildDefinition("IAP", "Fake", "", "", "YoFaGameServices.Core.IAP.Fake", true),
            new ProviderBuildDefinition("IAP", "UnityInAppPurchase", "GAME_SERVICES_UNITY_IN_APP_PURCHASE", "com.unity.purchasing", "YoFaGameServices.Core.IAP.UnityIAP", true, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(InAppPurchaseProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
