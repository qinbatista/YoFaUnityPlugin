#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    /// <summary>Creates and validates the one portable, source-controlled game-services configuration asset.</summary>
    public static class YoFaGameServicesProjectConfigurationEditor
    {
        [MenuItem("YoFaGameServices/Create or Validate Project Configuration")]
        public static void CreateOrValidateFromMenu()
        {
            YoFaGameServicesProjectConfiguration configuration = EnsureAssetExists();
            YoFaGameServicesCodeKeysGenerator.Generate();
            IReadOnlyList<string> errors = configuration.ValidatePortableStructure();
            if (errors.Count > 0) throw new InvalidOperationException("YoFaGameServices project configuration is invalid:\n- " + string.Join("\n- ", errors));

            Selection.activeObject = configuration;
            EditorGUIUtility.PingObject(configuration);
            Debug.Log("[YoFaGameServices Configuration] Validated " + AssetDatabase.GetAssetPath(configuration) + ". Configure the receiver's Unity Cloud project and store identifiers in this asset.");
        }

        public static YoFaGameServicesProjectConfiguration EnsureAssetExists()
        {
            YoFaGameServicesProjectConfiguration.ClearCachedAsset();
            YoFaGameServicesProjectConfiguration configuration;
            if (YoFaGameServicesProjectConfiguration.TryLoad(out configuration))
            {
                EnsurePreloadedAsset(configuration);
                YoFaGameServicesProjectConfiguration.CacheLoadedAsset(configuration);
                return configuration;
            }

            EnsureFolder("Assets/Scripts/YoFaGameServices");
            configuration = ScriptableObject.CreateInstance<YoFaGameServicesProjectConfiguration>();
            AssetDatabase.CreateAsset(configuration, YoFaGameServicesProjectConfiguration.AssetPath);
            ApplyCurrentProjectSeeds(configuration);
            EnsurePreloadedAsset(configuration);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            YoFaGameServicesProjectConfiguration.CacheLoadedAsset(configuration);
            return configuration;
        }

        private static void EnsurePreloadedAsset(YoFaGameServicesProjectConfiguration configuration)
        {
            UnityEngine.Object[] preloadedAssets = PlayerSettings.GetPreloadedAssets();
            foreach (UnityEngine.Object preloadedAsset in preloadedAssets)
            {
                if (preloadedAsset == configuration) return;
            }

            List<UnityEngine.Object> updatedPreloadedAssets = new List<UnityEngine.Object>(preloadedAssets) { configuration };
            PlayerSettings.SetPreloadedAssets(updatedPreloadedAssets.ToArray());
        }

        public static IReadOnlyList<string> GetExternalSetupWarnings()
        {
            List<string> warnings = new List<string>();
            YoFaGameServicesProjectConfiguration configuration;
            YoFaGameServicesProjectConfiguration.TryLoad(out configuration);
            if (configuration != null && configuration.UsesUnityChannelConfiguration)
            {
                string currentCloudProjectId = Application.cloudProjectId;
                if (string.IsNullOrWhiteSpace(currentCloudProjectId)) warnings.Add("Unity Services is not linked to a Cloud Project ID in Project Settings.");
                else if (!string.Equals(configuration.UnityCloudProjectId, currentCloudProjectId, StringComparison.OrdinalIgnoreCase)) warnings.Add("The Unity Channel Cloud Project ID does not match the Project Settings Cloud Project ID.");
            }
            if (string.IsNullOrWhiteSpace(PlayerSettings.companyName)) warnings.Add("Player Settings Company Name is empty.");
            if (string.IsNullOrWhiteSpace(PlayerSettings.productName)) warnings.Add("Player Settings Product Name is empty.");
            if (string.IsNullOrWhiteSpace(PlayerSettings.applicationIdentifier)) warnings.Add("Player Settings Application Identifier is empty.");
            return warnings.AsReadOnly();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path);
            string name = System.IO.Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(parent) || string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Invalid asset folder path: " + path);
            EnsureFolder(parent.Replace('\\', '/'));
            AssetDatabase.CreateFolder(parent.Replace('\\', '/'), name);
        }

        private static void ApplyCurrentProjectSeeds(YoFaGameServicesProjectConfiguration configuration)
        {
            SerializedObject serializedConfiguration = new SerializedObject(configuration);
            serializedConfiguration.FindProperty("_gameName").stringValue = PlayerSettings.productName;
            serializedConfiguration.FindProperty("_channelConfiguration").FindPropertyRelative("_unityCloudProjectId").stringValue = Application.cloudProjectId;
            serializedConfiguration.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(configuration);
        }
    }
}
#endif
