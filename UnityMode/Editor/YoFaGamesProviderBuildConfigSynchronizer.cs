using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    public static class YoFaGamesProviderBuildConfigSynchronizer
    {
        // Kept only so Apply Provider Configuration removes symbols from the former abbreviated purchase naming.
        private static readonly string[] LegacyInAppPurchaseSymbols =
        {
            "GS_IAP_UNITY",
            "GS_IAP_APPLE",
            "GS_IAP_GOOGLEPLAY",
            "GS_IAP_STEAM",
            "GS_IAP_CUSTOM"
        };

        [MenuItem("YoFaGameServices/Apply Provider Configuration")]
        public static void ApplyActiveProviderConfiguration()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            IYoFaGameServicesBuildConfiguration configuration = YoFaGameServicesBuildConfigurationLocator.Find();
            ServicePlatform platform = configuration.ResolvePlatform(ToServiceBuildTarget(target));
            Apply(configuration, target, platform);
            Debug.Log("YoFaGameServices applied provider configuration for " + target + " as " + platform + ".");
        }

        internal static void Apply(IYoFaGameServicesBuildConfiguration configuration, BuildTarget target, ServicePlatform platform)
        {
            BuildTargetGroup buildTargetGroup = BuildPipeline.GetBuildTargetGroup(target);
            NamedBuildTarget namedBuildTarget = NamedBuildTarget.FromBuildTargetGroup(buildTargetGroup);
            HashSet<string> currentSymbols = new HashSet<string>(PlayerSettings.GetScriptingDefineSymbols(namedBuildTarget).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            HashSet<string> controlledSymbols = GetControlledSymbols(configuration);
            HashSet<string> desiredSymbols = GetDesiredSymbols(configuration, platform);

            foreach (string controlledSymbol in controlledSymbols) currentSymbols.Remove(controlledSymbol);
            foreach (string desiredSymbol in desiredSymbols) currentSymbols.Add(desiredSymbol);

            PlayerSettings.SetScriptingDefineSymbols(namedBuildTarget, string.Join(";", currentSymbols));
        }

        internal static bool HasExpectedSymbols(IYoFaGameServicesBuildConfiguration configuration, BuildTarget target, ServicePlatform platform, out string reason)
        {
            BuildTargetGroup buildTargetGroup = BuildPipeline.GetBuildTargetGroup(target);
            NamedBuildTarget namedBuildTarget = NamedBuildTarget.FromBuildTargetGroup(buildTargetGroup);
            HashSet<string> currentSymbols = new HashSet<string>(PlayerSettings.GetScriptingDefineSymbols(namedBuildTarget).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            HashSet<string> desiredSymbols = GetDesiredSymbols(configuration, platform);
            HashSet<string> controlledSymbols = GetControlledSymbols(configuration);

            foreach (string controlledSymbol in controlledSymbols)
            {
                if (currentSymbols.Contains(controlledSymbol) == desiredSymbols.Contains(controlledSymbol)) continue;
                reason = "Expected provider/channel symbol '" + controlledSymbol + "' does not match the selected YoFaGameServices configuration. Run YoFaGameServices/Apply Provider Configuration.";
                return false;
            }

            reason = "";
            return true;
        }

        private static HashSet<string> GetControlledSymbols(IYoFaGameServicesBuildConfiguration configuration)
        {
            HashSet<string> symbols = new HashSet<string>(ServicePlatformBuildDefines.All);
            foreach (string legacySymbol in LegacyInAppPurchaseSymbols) symbols.Add(legacySymbol);
            foreach (ProviderBuildDefinition definition in configuration.GetProviderDefinitions())
            {
                if (!string.IsNullOrEmpty(definition.DefineSymbol)) symbols.Add(definition.DefineSymbol);
            }

            return symbols;
        }

        private static HashSet<string> GetDesiredSymbols(IYoFaGameServicesBuildConfiguration configuration, ServicePlatform platform)
        {
            HashSet<string> symbols = new HashSet<string>();
            string channelSymbol = ServicePlatformBuildDefines.Get(platform);
            if (!string.IsNullOrEmpty(channelSymbol)) symbols.Add(channelSymbol);

            foreach (ProviderBuildSelection selection in configuration.GetProviderSelections(platform))
            {
                if (selection.Definition != null && !string.IsNullOrEmpty(selection.Definition.DefineSymbol)) symbols.Add(selection.Definition.DefineSymbol);
            }

            return symbols;
        }

        internal static ServiceBuildTarget ToServiceBuildTarget(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.iOS:
                    return ServiceBuildTarget.IOS;
                case BuildTarget.Android:
                    return ServiceBuildTarget.Android;
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                    return ServiceBuildTarget.StandaloneWindows;
                case BuildTarget.StandaloneOSX:
                    return ServiceBuildTarget.StandaloneMac;
                case BuildTarget.StandaloneLinux64:
                    return ServiceBuildTarget.StandaloneLinux;
                case BuildTarget.WebGL:
                    return ServiceBuildTarget.WebGL;
                default:
                    return ServiceBuildTarget.Custom;
            }
        }
    }
}
