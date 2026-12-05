using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    public sealed class YoFaGamesBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public static void ValidateActiveBuildConfigurationFromCommandLine()
        {
            IYoFaGameServicesBuildConfiguration configuration = YoFaGameServicesBuildConfigurationLocator.Find();
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            ServicePlatform platform = configuration.ResolvePlatform(YoFaGamesProviderBuildConfigSynchronizer.ToServiceBuildTarget(target));
            List<string> failures = Validate(configuration, target, platform);
            if (failures.Count > 0) throw new BuildFailedException("YoFaGameServices active build configuration failed:\n- " + string.Join("\n- ", failures));
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            IYoFaGameServicesBuildConfiguration configuration = YoFaGameServicesBuildConfigurationLocator.Find();
            ServicePlatform platform = configuration.ResolvePlatform(YoFaGamesProviderBuildConfigSynchronizer.ToServiceBuildTarget(report.summary.platform));
            List<string> failures = Validate(configuration, report.summary.platform, platform);
            if (failures.Count > 0) throw new BuildFailedException("YoFaGameServices build validation failed:\n- " + string.Join("\n- ", failures));
        }

        internal static List<string> Validate(IYoFaGameServicesBuildConfiguration configuration, BuildTarget target, ServicePlatform platform)
        {
            List<string> failures = new List<string>();
            string symbolReason;
            if (!YoFaGamesProviderBuildConfigSynchronizer.HasExpectedSymbols(configuration, target, platform, out symbolReason)) failures.Add(symbolReason);

            foreach (ServiceResult configurationResult in configuration.ValidateConfiguration(platform))
            {
                if (!configurationResult.Succeeded) failures.Add(configurationResult.Message);
            }

            HashSet<string> playerAssemblyNames = new HashSet<string>();
            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.Player)) playerAssemblyNames.Add(assembly.name);

            foreach (ProviderBuildSelection selection in configuration.GetProviderSelections(platform))
            {
                ProviderBuildDefinition definition = selection.Definition;
                if (definition == null)
                {
                    failures.Add("A selected provider has no build definition.");
                    continue;
                }

                if (!definition.Supports(platform)) failures.Add(definition.ModuleName + " provider " + definition.ProviderName + " does not support " + platform + ".");
                if (!definition.IsImplementationComplete) failures.Add(definition.ModuleName + " provider " + definition.ProviderName + " is selected but its SDK adapter is not implemented. Select None/Fake or implement the isolated provider assembly.");
                if (!string.IsNullOrEmpty(definition.RequiredPackageName) && !IsPackageInstalled(definition.RequiredPackageName)) failures.Add(definition.ModuleName + " provider " + definition.ProviderName + " requires package " + definition.RequiredPackageName + ".");
                if (!string.IsNullOrEmpty(definition.ProviderAssemblyName) && definition.IsImplementationComplete && !playerAssemblyNames.Contains(definition.ProviderAssemblyName)) failures.Add(definition.ModuleName + " provider assembly " + definition.ProviderAssemblyName + " is excluded from this build.");
            }

            if (IsLevelPlaySelected(configuration, platform))
            {
                string levelPlaySettingsFailure;
                if (!YoFaGamesLevelPlayBuildSettingsValidator.TryValidateManualInitialization(out levelPlaySettingsFailure)) failures.Add(levelPlaySettingsFailure);

                string levelPlayDependenciesFailure;
                if (!YoFaGamesLevelPlayBuildSettingsValidator.TryValidateManagedDependencies(out levelPlayDependenciesFailure)) failures.Add(levelPlayDependenciesFailure);
            }

            return failures;
        }

        private static bool IsLevelPlaySelected(IYoFaGameServicesBuildConfiguration configuration, ServicePlatform platform)
        {
            foreach (ProviderBuildSelection selection in configuration.GetProviderSelections(platform))
            {
                if (selection.Definition != null && selection.Definition.ModuleName == "Ads" && selection.Definition.ProviderName == "LevelPlay") return true;
            }

            return false;
        }

        private static bool IsPackageInstalled(string packageName)
        {
            foreach (UnityEditor.PackageManager.PackageInfo package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (package.name == packageName) return true;
            }

            return false;
        }
    }
}
