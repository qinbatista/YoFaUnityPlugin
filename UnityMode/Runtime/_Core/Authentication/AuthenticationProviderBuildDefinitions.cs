using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    public static class AuthenticationProviderBuildDefinitions
    {
        private static readonly IReadOnlyList<ProviderBuildDefinition> Definitions = new[]
        {
            new ProviderBuildDefinition("Authentication", "None", "", "", "YoFaGameServices.Core.Authentication.Null", true),
            new ProviderBuildDefinition("Authentication", "Fake", "", "", "YoFaGameServices.Core.Authentication.Fake", true),
            new ProviderBuildDefinition("Authentication", "UnityAuthentication", "GS_AUTH_UNITY", "com.unity.services.authentication", "YoFaGameServices.Core.Authentication.UnityAuthentication", true, ServicePlatform.Editor, ServicePlatform.IOSAppStore, ServicePlatform.AndroidGooglePlay, ServicePlatform.WindowsStandalone, ServicePlatform.MacStandalone, ServicePlatform.LinuxStandalone),
            new ProviderBuildDefinition("Authentication", "AppleGameCenter", "GS_AUTH_APPLE_GAMECENTER", "com.apple.unityplugin.gamekit", "YoFaGameServices.Core.Authentication.AppleGameCenter", true, ServicePlatform.IOSAppStore),
            new ProviderBuildDefinition("Authentication", "AppleSignIn", "GS_AUTH_APPLE", "com.lupidan.apple-signin-unity", "", false, ServicePlatform.IOSAppStore),
            new ProviderBuildDefinition("Authentication", "GooglePlayGames", "GS_AUTH_GOOGLEPLAY", "com.google.play.games", "YoFaGameServices.Core.Authentication.GooglePlayGames", true, ServicePlatform.AndroidGooglePlay),
            new ProviderBuildDefinition("Authentication", "Steam", "GS_AUTH_STEAM", "com.steamworks.net", "", false, ServicePlatform.WindowsSteam, ServicePlatform.MacSteam, ServicePlatform.LinuxSteam),
            new ProviderBuildDefinition("Authentication", "Custom", "GS_AUTH_CUSTOM", "", "", false)
        };

        public static IReadOnlyList<ProviderBuildDefinition> All => Definitions;

        public static ProviderBuildDefinition Get(AuthenticationProviderType providerType)
        {
            foreach (ProviderBuildDefinition definition in Definitions)
            {
                if (definition.ProviderName == providerType.ToString()) return definition;
            }

            return null;
        }
    }
}
