using System;
using System.Collections.Generic;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    [YoFaGameServicesBuildConfiguration]
    public sealed class YoFaGameServicesBuildConfigurationCore : IYoFaGameServicesBuildConfiguration
    {
        private const string AppleStoreInAppPurchaseTestProfileName = "apple-iap-test";
        private const string AndroidGooglePlayInAppPurchaseTestProfileName = "android-iap-test";
        private const string AndroidGooglePlayTestProfileName = "android-google-play-test";
        private const string AndroidCloudServicesTestProfileName = "android-cloud-services-test";
        private const string WindowsCloudServicesTestProfileName = "windows-cloud-services-test";
        private const string MacCloudServicesTestProfileName = "macos-cloud-services-test";
        private const string LinuxCloudServicesTestProfileName = "linux-cloud-services-test";
        private const string AnalyticsCloudTestProfileName = "analytics-cloud-test";
        private const string AppleAdsTestProfileName = "apple-ads-test";
        private const string AndroidAdsTestProfileName = "android-ads-test";
        private static readonly IReadOnlyList<GameServiceModule> InAppPurchaseTestModules = new[] { GameServiceModule.IAP };
        private static readonly IReadOnlyList<GameServiceModule> AnalyticsCloudTestModules = new[] { GameServiceModule.Analytics };
        private static readonly IReadOnlyList<GameServiceModule> SteamAnalyticsCloudTestModules = new[] { GameServiceModule.Analytics, GameServiceModule.RemoteConfig };
        private static readonly IReadOnlyList<GameServiceModule> AdsTestModules = new[] { GameServiceModule.Ads };
        private static readonly IReadOnlyList<GameServiceModule> CloudServicesTestModules = new[] { GameServiceModule.Analytics, GameServiceModule.Authentication, GameServiceModule.CloudSave, GameServiceModule.CrashReporting, GameServiceModule.RemoteConfig };
        private static readonly IReadOnlyList<GameServiceModule> GooglePlayTestModules = new[] { GameServiceModule.IAP, GameServiceModule.Analytics, GameServiceModule.Authentication, GameServiceModule.CloudSave, GameServiceModule.CrashReporting, GameServiceModule.RemoteConfig };

        public string GameName => YoFaGameServicesProjectConfiguration.LoadRequired().GameName;

        // code-gate: semantic-boundary=Adapts Unity build targets through the shared configuration resolver.
        public ServicePlatform ResolvePlatform(ServiceBuildTarget buildTarget)
        {
            return YoFaGameServicesConfigurationCore.ResolvePlatform(buildTarget);
        }

        public IReadOnlyList<ProviderBuildSelection> GetProviderSelections(ServicePlatform platform)
        {
            List<ProviderBuildSelection> selections = new List<ProviderBuildSelection>();
            foreach (GameServiceModule module in GetBuildModules(platform))
            {
                IYoFaGameServicesModuleContributor contributor;
                ProviderBuildSelection selection;
                if (YoFaGameServicesModuleRegistry.TryGetContributor(module, out contributor) && contributor.TryGetBuildSelection(platform, out selection)) selections.Add(selection);
            }

            return selections.AsReadOnly();
        }

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            List<ProviderBuildDefinition> definitions = new List<ProviderBuildDefinition>();
            foreach (IYoFaGameServicesModuleContributor contributor in YoFaGameServicesModuleRegistry.GetContributors()) definitions.AddRange(contributor.GetProviderDefinitions());
            return definitions.AsReadOnly();
        }

        public IReadOnlyList<ServiceResult> ValidateConfiguration(ServicePlatform platform)
        {
            List<ServiceResult> results = new List<ServiceResult>();
            YoFaGameServicesProjectConfiguration projectConfiguration;
            if (!YoFaGameServicesProjectConfiguration.TryLoad(out projectConfiguration))
            {
                results.Add(ServiceResult.Failure(ServiceError.Configuration, "Missing preloaded YoFaGameServices project configuration asset."));
                return results.AsReadOnly();
            }

            string profileError = GetTestProfileValidationError(platform);
            if (!string.IsNullOrEmpty(profileError))
            {
                results.Add(ServiceResult.Failure(ServiceError.Configuration, profileError));
                return results.AsReadOnly();
            }

            IReadOnlyList<GameServiceModule> modules = GetBuildModules(platform);
            bool requiresUnityCloud;
            foreach (string structureError in projectConfiguration.ValidateBuildStructure(platform, modules, out requiresUnityCloud)) results.Add(ServiceResult.Failure(ServiceError.Configuration, structureError));
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(YoFaGameServicesConfigurationCore.TestProfileEnvironmentVariable)))
            {
                foreach (string testValueError in projectConfiguration.ValidateTestValues(modules)) results.Add(ServiceResult.Failure(ServiceError.Configuration, testValueError));
            }
            if (requiresUnityCloud)
            {
                if (string.IsNullOrWhiteSpace(Application.cloudProjectId)) results.Add(ServiceResult.Failure(ServiceError.Configuration, "Unity Services is not linked to a Cloud Project ID in Project Settings."));
                else if (!string.Equals(projectConfiguration.UnityCloudProjectId, Application.cloudProjectId, StringComparison.OrdinalIgnoreCase)) results.Add(ServiceResult.Failure(ServiceError.Configuration, "The Unity Channel Cloud Project ID does not match the Project Settings Cloud Project ID."));
            }
            if (results.Count > 0) return results.AsReadOnly();

            foreach (GameServiceModule module in modules)
            {
                IYoFaGameServicesModuleContributor contributor;
                if (!YoFaGameServicesModuleRegistry.TryGetContributor(module, out contributor))
                {
                    results.Add(ServiceResult.Failure(ServiceError.Disabled, module + " module is selected by the build profile but its assembly is not installed."));
                    continue;
                }

                ProviderBuildSelection selection;
                if (!contributor.TryGetBuildSelection(platform, out selection))
                {
                    results.Add(ServiceResult.Failure(ServiceError.Configuration, module + " is not mapped for " + platform + "."));
                    continue;
                }

                if (selection.Definition == null)
                {
                    results.Add(ServiceResult.Failure(ServiceError.Configuration, module + " selected provider has no build definition."));
                    continue;
                }

                if (!selection.Definition.Supports(platform)) results.Add(ServiceResult.Failure(ServiceError.UnsupportedPlatform, selection.Definition.ModuleName + " provider " + selection.Definition.ProviderName + " does not support " + platform + "."));
                results.Add(contributor.ValidateForBuild(platform));
            }

            return results.AsReadOnly();
        }

        private static IReadOnlyList<GameServiceModule> GetBuildModules(ServicePlatform platform)
        {
            string profile = Environment.GetEnvironmentVariable(YoFaGameServicesConfigurationCore.TestProfileEnvironmentVariable);
            if (string.Equals(profile, AppleStoreInAppPurchaseTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.IOSAppStore) return InAppPurchaseTestModules;
            if (string.Equals(profile, AndroidGooglePlayInAppPurchaseTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.AndroidGooglePlay) return InAppPurchaseTestModules;
            if (string.Equals(profile, AndroidGooglePlayTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.AndroidGooglePlay) return GooglePlayTestModules;
            if (string.Equals(profile, YoFaGameServicesConfigurationCore.AppleCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.IOSAppStore) return CloudServicesTestModules;
            if (string.Equals(profile, AndroidCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.AndroidGooglePlay) return CloudServicesTestModules;
            if (string.Equals(profile, WindowsCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.WindowsStandalone) return CloudServicesTestModules;
            if (string.Equals(profile, MacCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.MacStandalone) return CloudServicesTestModules;
            if (string.Equals(profile, LinuxCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.LinuxStandalone) return CloudServicesTestModules;
            if (string.Equals(profile, AnalyticsCloudTestProfileName, StringComparison.OrdinalIgnoreCase) && IsAnalyticsCloudTestPlatform(platform)) return platform == ServicePlatform.WindowsSteam || platform == ServicePlatform.MacSteam || platform == ServicePlatform.LinuxSteam ? SteamAnalyticsCloudTestModules : AnalyticsCloudTestModules;
            if (string.Equals(profile, AppleAdsTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.IOSAppStore) return AdsTestModules;
            if (string.Equals(profile, AndroidAdsTestProfileName, StringComparison.OrdinalIgnoreCase) && platform == ServicePlatform.AndroidGooglePlay) return AdsTestModules;

            List<GameServiceModule> modules = new List<GameServiceModule>();
            foreach (IYoFaGameServicesModuleContributor contributor in YoFaGameServicesModuleRegistry.GetContributors()) modules.Add(contributor.Module);
            return modules.AsReadOnly();
        }

        private static string GetTestProfileValidationError(ServicePlatform platform)
        {
            string profile = Environment.GetEnvironmentVariable(YoFaGameServicesConfigurationCore.TestProfileEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(profile)) return string.Empty;
            if (string.Equals(profile, AppleStoreInAppPurchaseTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.IOSAppStore ? string.Empty : "YOFA_GAMESERVICES_PROFILE=apple-iap-test only supports the iOS App Store target.";
            if (string.Equals(profile, AndroidGooglePlayInAppPurchaseTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.AndroidGooglePlay ? string.Empty : "YOFA_GAMESERVICES_PROFILE=android-iap-test only supports the Android Google Play target.";
            if (string.Equals(profile, AndroidGooglePlayTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.AndroidGooglePlay ? string.Empty : "YOFA_GAMESERVICES_PROFILE=android-google-play-test only supports the Android Google Play target.";
            if (string.Equals(profile, YoFaGameServicesConfigurationCore.AppleCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.IOSAppStore ? string.Empty : "YOFA_GAMESERVICES_PROFILE=apple-cloud-services-test only supports the iOS App Store target.";
            if (string.Equals(profile, AndroidCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.AndroidGooglePlay ? string.Empty : "YOFA_GAMESERVICES_PROFILE=android-cloud-services-test only supports the Android Google Play target.";
            if (string.Equals(profile, WindowsCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.WindowsStandalone ? string.Empty : "YOFA_GAMESERVICES_PROFILE=windows-cloud-services-test only supports the Windows standalone target.";
            if (string.Equals(profile, MacCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.MacStandalone ? string.Empty : "YOFA_GAMESERVICES_PROFILE=macos-cloud-services-test only supports the macOS standalone target.";
            if (string.Equals(profile, LinuxCloudServicesTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.LinuxStandalone ? string.Empty : "YOFA_GAMESERVICES_PROFILE=linux-cloud-services-test only supports the Linux standalone target.";
            if (string.Equals(profile, AnalyticsCloudTestProfileName, StringComparison.OrdinalIgnoreCase)) return IsAnalyticsCloudTestPlatform(platform) ? string.Empty : "YOFA_GAMESERVICES_PROFILE=analytics-cloud-test requires a player target supported by Unity Analytics.";
            if (string.Equals(profile, AppleAdsTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.IOSAppStore ? string.Empty : "YOFA_GAMESERVICES_PROFILE=apple-ads-test only supports the iOS App Store target.";
            if (string.Equals(profile, AndroidAdsTestProfileName, StringComparison.OrdinalIgnoreCase)) return platform == ServicePlatform.AndroidGooglePlay ? string.Empty : "YOFA_GAMESERVICES_PROFILE=android-ads-test only supports the Android Google Play target.";
            return "YOFA_GAMESERVICES_PROFILE=" + profile + " is not a known Unity CLI test profile.";
        }

        private static bool IsAnalyticsCloudTestPlatform(ServicePlatform platform)
        {
            return platform != ServicePlatform.Custom;
        }
    }
}
