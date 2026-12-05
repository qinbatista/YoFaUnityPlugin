using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    /// <summary>Packages a native-editable configuration without adding generated files to Assets.</summary>
    public sealed class YoFaGamesNativeConfigurationBuildProcessor : BuildPlayerProcessor
    {
        public override int callbackOrder => 100;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            YoFaGameServicesProjectConfiguration source = YoFaGameServicesProjectConfiguration.LoadRequired();
            if (!source.NativeConfigurationRequired) return;
            BuildTarget target = context.BuildPlayerOptions.target;
            if (target != BuildTarget.Android && target != BuildTarget.iOS) throw new BuildFailedException("Native Configuration Required supports Android and iOS builds only.");
            string platform = YoFaGamesDisposableBuildPath.GetPlatformSlug(target);
            string output = PrepareOutputDirectory(platform);
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)));
            ServiceBuildTarget serviceTarget = target == BuildTarget.iOS ? ServiceBuildTarget.IOS : ServiceBuildTarget.Android;
            ServicePlatform configuredPlatform = YoFaGameServicesBuildConfigurationLocator.Find().ResolvePlatform(serviceTarget);
            string environmentId = source.GetPlatform(configuredPlatform).RemoteConfigEnvironmentId;
            YoFaGamesNativeConfigurationDocument document = YoFaGamesNativeConfiguration.CreateDocument(source, identifier, environmentId);
            string json = JsonUtility.ToJson(document, true) + "\n";
            YoFaGameServicesProjectConfiguration verified = YoFaGamesNativeConfiguration.CreateValidatedRuntimeCopy(source, json, identifier, Application.cloudProjectId);
            UnityEngine.Object.DestroyImmediate(verified);
            string file = Path.Combine(output, YoFaGamesNativeConfiguration.FileName);
            File.WriteAllText(file, json, new UTF8Encoding(false));
            context.AddAdditionalPathToStreamingAssets(file, YoFaGamesNativeConfiguration.FileName);
            Debug.Log("[YOFA_NATIVE_CONFIG] state=packaged schema=1 platform=" + platform + " cloud_binding_matches=true");
        }

        internal static string PrepareOutputDirectory(string platform)
        {
            string publisherDirectory = Environment.GetEnvironmentVariable("YOFA_PUBLISHER_NATIVE_CONFIG_DIR");
            if (!string.IsNullOrEmpty(publisherDirectory)) return ValidatePublisherDirectory(platform, publisherDirectory);
            string configuredOutput = Environment.GetEnvironmentVariable(YoFaGamesDisposableBuildPath.OutputDirectoryEnvironmentVariable);
            string prefix = "temp-" + platform + "-";
            string workspaceName = Path.GetFileName(configuredOutput ?? string.Empty);
            if (!workspaceName.StartsWith(prefix, StringComparison.Ordinal)) throw new BuildFailedException("Native configuration packaging requires the matching Publisher export owner.");
            return YoFaGamesDisposableBuildPath.PrepareOutputDirectory(platform, workspaceName.Substring(prefix.Length));
        }

        private static string ValidatePublisherDirectory(string platform, string configuredDirectory)
        {
            const string markerName = ".yofa-publisher-native-config-owner.json";
            string token = Environment.GetEnvironmentVariable("YOFA_PUBLISHER_NATIVE_CONFIG_TOKEN");
            if (string.IsNullOrWhiteSpace(token)) throw new BuildFailedException("Publisher native configuration owner token is missing.");
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string localDirectory = Path.Combine(projectRoot, "Cache", "temp-" + platform + "-native-config");
            string configuredFullPath = Path.GetFullPath(configuredDirectory);
            string configuredCache = Path.GetDirectoryName(configuredFullPath);
            StringComparison comparison = Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!string.Equals(Path.GetFileName(configuredFullPath), "temp-" + platform + "-native-config", StringComparison.Ordinal) || !string.Equals(Path.GetFileName(configuredCache), "Cache", StringComparison.Ordinal)) throw new BuildFailedException("Publisher native configuration workspace is invalid.");
            foreach (string directory in new string[] { projectRoot, Path.GetDirectoryName(localDirectory), localDirectory, configuredCache, configuredFullPath })
            {
                if (!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("Publisher native configuration requires an existing plain owner directory.");
            }
            string localMarker = Path.Combine(localDirectory, markerName);
            string configuredMarker = Path.Combine(configuredFullPath, markerName);
            foreach (string file in new string[] { localMarker, configuredMarker })
            {
                if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("Publisher native configuration owner marker is missing or unsafe.");
            }
            // Publisher may launch Unity through a temporary Windows short-path alias.
            // Both views must contain the exact marker bound to the private child token.
            string markerJson = File.ReadAllText(configuredMarker);
            if (!string.Equals(markerJson, File.ReadAllText(localMarker), StringComparison.Ordinal)) throw new BuildFailedException("Publisher native configuration belongs to another isolated project.");
            PublisherOwnerMarker marker = JsonUtility.FromJson<PublisherOwnerMarker>(markerJson);
            string tokenHash;
            using (SHA256 sha256 = SHA256.Create()) tokenHash = BitConverter.ToString(sha256.ComputeHash(Encoding.UTF8.GetBytes(token))).Replace("-", string.Empty).ToLowerInvariant();
            if (marker == null || marker.schemaVersion != 1 || marker.platform != platform || marker.tokenSha256 != tokenHash || string.IsNullOrWhiteSpace(marker.workspace) || string.IsNullOrWhiteSpace(marker.projectRoot)) throw new BuildFailedException("Publisher native configuration owner does not match this export.");
            if (!string.Equals(Path.GetFullPath(marker.workspace), configuredFullPath, comparison) || !string.Equals(Path.GetFullPath(marker.projectRoot), Path.GetDirectoryName(configuredCache), comparison)) throw new BuildFailedException("Publisher native configuration marker path does not match its workspace.");
            return localDirectory;
        }

        [Serializable]
        private sealed class PublisherOwnerMarker
        {
            public int schemaVersion;
            public string platform;
            public string projectRoot;
            public string workspace;
            public string tokenSha256;
        }
    }
}
