using System;
using System.IO;
using System.Xml;
using UnityEditor;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    /// <summary>Prevents the LevelPlay package auto initializer from competing with the isolated provider adapter.</summary>
    public static class YoFaGamesLevelPlayBuildSettingsValidator
    {
        private const string MediationSettingsAssetPath = "Assets/LevelPlay/Resources/LevelPlayMediationSettings.asset";
        private const string AutomaticInitializationPropertyName = "EnableIronsourceSDKInitAPI";
        private const string CoreDependencyFilePath = "Assets/LevelPlay/Editor/IronSourceSDKDependencies.xml";
        private const string UnityAdsAdapterDependencyFilePath = "Assets/LevelPlay/Editor/ISUnityAdsAdapterDependencies.xml";

        [UnityEditor.MenuItem("YoFaGameServices/Install LevelPlay Dependencies")]
        public static void InstallPackageDependencies()
        {
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(YoFaGamesLevelPlayBuildSettingsValidator).Assembly);
            if (package != null)
            {
                string projectRoot = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
                string[] paths = { CoreDependencyFilePath, UnityAdsAdapterDependencyFilePath };
                foreach (string path in paths)
                {
                    string source = Path.Combine(package.resolvedPath, "Samples~", "LevelPlay", path);
                    string target = Path.Combine(projectRoot, path);
                    if (!File.Exists(source)) throw new FileNotFoundException("Missing packaged LevelPlay dependency", source);
                    if (File.Exists(target) && File.ReadAllText(source).Trim() != File.ReadAllText(target).Trim())
                        throw new System.InvalidOperationException("Review the existing LevelPlay dependency before applying the package version: " + path);
                }
                foreach (string path in paths)
                {
                    string source = Path.Combine(package.resolvedPath, "Samples~", "LevelPlay", path);
                    string target = Path.Combine(projectRoot, path);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    if (!File.Exists(target)) File.Copy(source, target);
                    if (!File.Exists(target + ".meta")) File.Copy(source + ".meta", target + ".meta");
                }
                UnityEditor.AssetDatabase.Refresh();
            }
            if (!TryValidateManagedDependencies(out string reason)) throw new System.InvalidOperationException(reason);
        }
        private const string CoreSdkUnityVersion = "9.7.0";
        private const string UnityAdsAdapterUnityVersion = "5.13.0.0";
        private const string CoreSdkIosPodVersion = "9.7.0.0";
        private const string UnityAdsAdapterIosPodVersion = "5.11.0.0";

        private static readonly string[] CoreSdkAndroidPackages =
        {
            "com.unity3d.ads-mediation:mediation-sdk:9.7.0",
            "com.google.android.gms:play-services-ads-identifier:18.1.0"
        };

        private static readonly string[] UnityAdsAdapterAndroidPackages =
        {
            "com.unity3d.ads-mediation:unityads-adapter:5.12.0",
            "com.unity3d.ads:unity-ads:4.20.0"
        };

        public static bool TryValidateManualInitialization(out string failure)
        {
            UnityEngine.Object settingsAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MediationSettingsAssetPath);
            if (settingsAsset == null)
            {
                failure = "";
                return true;
            }

            SerializedObject serializedSettings = new SerializedObject(settingsAsset);
            SerializedProperty automaticInitialization = serializedSettings.FindProperty(AutomaticInitializationPropertyName);
            if (automaticInitialization == null)
            {
                failure = "LevelPlay mediation settings could not be read. Keep automatic initialization disabled or remove the stale settings asset before building.";
                return false;
            }

            if (!automaticInitialization.boolValue)
            {
                failure = "";
                return true;
            }

            failure = "LevelPlay automatic initialization is enabled in Assets/LevelPlay/Resources/LevelPlayMediationSettings.asset. Disable it because LevelPlayAdsProvider owns LevelPlay.Init(appKey).";
            return false;
        }

        /// <summary>Ensures mobile builds retain the LevelPlay core SDK and the project's first-party Unity Ads adapter baseline.</summary>
        public static bool TryValidateManagedDependencies(out string failure)
        {
            if (!TryValidateDependencyFile(
                    CoreDependencyFilePath,
                    CoreSdkUnityVersion,
                    CoreSdkAndroidPackages,
                    "IronSourceSDK",
                    CoreSdkIosPodVersion,
                    out failure))
            {
                return false;
            }

            string unityAdsIosPodVersion = UnityAdsAdapterIosPodVersion;
            foreach (UnityEditor.PackageManager.PackageInfo package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                // This adapter's vendor podspec requires UnityAds 4.19.0; 5.11 requires 4.20.0.
                if (package.name == "com.unity.ads" && package.version == "4.19.0") unityAdsIosPodVersion = "5.9.0.0";
            }
            return TryValidateDependencyFile(UnityAdsAdapterDependencyFilePath, UnityAdsAdapterUnityVersion, UnityAdsAdapterAndroidPackages, "IronSourceUnityAdsAdapter", unityAdsIosPodVersion, out failure);
        }

        private static bool TryValidateDependencyFile(
            string dependencyFilePath,
            string expectedUnityVersion,
            string[] expectedAndroidPackages,
            string expectedIosPodName,
            string expectedIosPodVersion,
            out string failure)
        {
            string resolvedDependencyFilePath = ResolveProjectAssetPath(dependencyFilePath);
            if (!File.Exists(resolvedDependencyFilePath))
            {
                failure = "LevelPlay dependency file is missing: " + dependencyFilePath + ". Install the matching SDK or adapter through the LevelPlay Network Manager, then run the dependency resolver.";
                return false;
            }

            XmlDocument document = new XmlDocument();
            try
            {
                document.Load(resolvedDependencyFilePath);
            }
            catch (Exception exception)
            {
                failure = "LevelPlay dependency file is invalid: " + dependencyFilePath + ". " + exception.Message;
                return false;
            }

            XmlNode unityVersion = document.SelectSingleNode("/dependencies/unityversion");
            string actualUnityVersion = unityVersion == null ? string.Empty : unityVersion.InnerText.Trim();
            if (!string.Equals(actualUnityVersion, expectedUnityVersion, StringComparison.Ordinal))
            {
                failure = "LevelPlay dependency file has an unexpected Unity package version: " + dependencyFilePath + ". Expected " + expectedUnityVersion + " but found " + (string.IsNullOrEmpty(actualUnityVersion) ? "no unityversion value" : actualUnityVersion) + ".";
                return false;
            }

            foreach (string expectedAndroidPackage in expectedAndroidPackages)
            {
                if (ContainsAndroidPackage(document, expectedAndroidPackage)) continue;

                failure = "LevelPlay dependency file is missing Android package " + expectedAndroidPackage + ": " + dependencyFilePath + ".";
                return false;
            }

            if (!ContainsIosPod(document, expectedIosPodName, expectedIosPodVersion))
            {
                failure = "LevelPlay dependency file is missing iOS pod " + expectedIosPodName + " " + expectedIosPodVersion + ": " + dependencyFilePath + ".";
                return false;
            }

            failure = string.Empty;
            return true;
        }

        private static string ResolveProjectAssetPath(string assetPath)
        {
            const string AssetsPathPrefix = "Assets/";
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith(AssetsPathPrefix, StringComparison.Ordinal)) return assetPath;

            string relativeAssetPath = assetPath.Substring(AssetsPathPrefix.Length).Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(UnityEngine.Application.dataPath, relativeAssetPath);
        }

        private static bool ContainsAndroidPackage(XmlDocument document, string expectedSpec)
        {
            XmlNodeList packages = document.SelectNodes("/dependencies/androidPackages/androidPackage");
            if (packages == null) return false;

            foreach (XmlNode package in packages)
            {
                XmlAttribute specification = package.Attributes == null ? null : package.Attributes["spec"];
                if (specification != null && string.Equals(specification.Value, expectedSpec, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        private static bool ContainsIosPod(XmlDocument document, string expectedName, string expectedVersion)
        {
            XmlNodeList pods = document.SelectNodes("/dependencies/iosPods/iosPod");
            if (pods == null) return false;

            foreach (XmlNode pod in pods)
            {
                XmlAttribute name = pod.Attributes == null ? null : pod.Attributes["name"];
                XmlAttribute version = pod.Attributes == null ? null : pod.Attributes["version"];
                if (name != null
                    && version != null
                    && string.Equals(name.Value, expectedName, StringComparison.Ordinal)
                    && string.Equals(version.Value, expectedVersion, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
