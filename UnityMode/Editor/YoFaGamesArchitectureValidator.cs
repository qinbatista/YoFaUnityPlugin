using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    public static class YoFaGamesArchitectureValidator
    {
        private static readonly string[] VendorMarkers =
        {
            "using Unity.Services",
            "Unity.Services.",
            "using Unity.Services.LevelPlay",
            "Unity.Services.LevelPlay.",
            "using UnityEngine.Analytics",
            "UnityEngine.Analytics.",
            "using GameAnalyticsSDK",
            "GameAnalyticsSDK.",
            "using Steamworks",
            "Steamworks.",
            "using IronSource",
            "IronSource.",
            "using Firebase",
            "Firebase.",
            "using Sentry",
            "Sentry.",
            "using GoogleMobileAds",
            "GoogleMobileAds."
        };

        [MenuItem("YoFaGameServices/Validate Architecture")]
        public static void ValidateFromMenu()
        {
            ValidateArchitecture();
            Debug.Log("YoFaGameServices architecture validation passed.");
        }

        public static void ValidateFromCommandLine()
        {
            ValidateArchitecture();
        }

        private static void ValidateArchitecture()
        {
            List<string> failures = new List<string>();
            string scriptsRoot = Path.Combine(Application.dataPath, "Scripts");
            if (!Directory.Exists(scriptsRoot)) throw new BuildFailedException("YoFaGameServices validation could not find Assets/Scripts.");

            foreach (string scriptPath in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string normalizedPath = scriptPath.Replace('\\', '/');
                string content = File.ReadAllText(scriptPath);
                string assetPath = "Assets" + normalizedPath.Substring(Application.dataPath.Length);
                string assemblyName = UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(assetPath);
                if (Path.GetFileNameWithoutExtension(assemblyName) == "YoFaGameServices.Core.Ads.Custom") continue;
                bool importsLevelPlaySdk = HasUsingDirective(content, "using Unity.Services.LevelPlay;")
                    || HasUsingDirective(content, "using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;");
                if (importsLevelPlaySdk && !normalizedPath.Contains("/YoFaGameServices/_Core/Ads/_Providers/LevelPlay/"))
                {
                    failures.Add("LevelPlay SDK usage must remain inside the isolated Ads provider folder: " + normalizedPath);
                }

                if (normalizedPath.Contains("/YoFaGameServices/")) continue;

                // Receiver-owned wallet implementations may call their Cloud backend without joining a Unity provider assembly.
                string vendorContent = IsReceiverWalletBackend(scriptPath)
                    ? Regex.Replace(content, @"\bUnity\.Services\.(Authentication|CloudCode)\b", "ReceiverWallet.$1")
                    : content;

                foreach (string marker in VendorMarkers)
                {
                    if (vendorContent.Contains(marker)) failures.Add("Vendor SDK marker " + marker + " is outside a provider folder: " + normalizedPath);
                }
            }

            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(YoFaGamesArchitectureValidator).Assembly);
            string sdkRoot = package == null ? Path.Combine(scriptsRoot, "YoFaGameServices") : Path.Combine(package.resolvedPath, "Runtime");
            foreach (string asmdefPath in Directory.GetFiles(sdkRoot, "*.asmdef", SearchOption.AllDirectories))
            {
                string normalizedPath = asmdefPath.Replace('\\', '/');
                if (!normalizedPath.Contains("/_Providers/") || normalizedPath.Contains("/_Providers/Fake/") || normalizedPath.Contains("/_Providers/Null/")) continue;
                if (!File.ReadAllText(asmdefPath).Contains("defineConstraints")) failures.Add("Provider asmdef is missing define constraints: " + normalizedPath);
            }

            if (failures.Count > 0) throw new BuildFailedException("YoFaGameServices architecture validation failed:\n- " + string.Join("\n- ", failures));
        }

        private static bool IsReceiverWalletBackend(string scriptPath)
        {
            string relativePath = "Assets" + scriptPath.Substring(Application.dataPath.Length).Replace('\\', '/');
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(relativePath);
            Type scriptType = script == null ? null : script.GetClass();
            if (scriptType == null) return false;
            foreach (Type implementedInterface in scriptType.GetInterfaces())
            {
                if (implementedInterface.FullName == "YoFaUnityPlugin.YoFaGameServices.IAP.IInAppPurchaseWalletBackend") return true;
            }

            return false;
        }

        private static bool HasUsingDirective(string content, string directive)
        {
            using (StringReader reader = new StringReader(content))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.Equals(line.Trim(), directive, StringComparison.Ordinal)) return true;
                }
            }

            return false;
        }
    }
}
