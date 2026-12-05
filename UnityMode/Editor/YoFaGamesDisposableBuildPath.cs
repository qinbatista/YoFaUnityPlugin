using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    /// <summary>Validates the disposable Cache output directory owned by the external test wrapper.</summary>
    public static class YoFaGamesDisposableBuildPath
    {
        public const string OutputDirectoryEnvironmentVariable = "YOFA_DISPOSABLE_OUTPUT_DIR";
        public const string IsolatedUnityProjectEnvironmentVariable = "YOFA_DISPOSABLE_ISOLATED_UNITY_PROJECT";
        public const string OwnerTokenEnvironmentVariable = "YOFA_DISPOSABLE_OWNER_TOKEN";
        public const string OwnerMarkerFileName = ".yofa-disposable-owner.json";
        public const string IsolatedUnityProjectDirectoryName = "unity-project";

        public static string PrepareOutputDirectory(string platform, string scope)
        {
            ValidateSlug(platform, "platform");
            ValidateSlug(scope, "scope");
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            StringComparison comparison = Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            string configuredOutputDirectory = Environment.GetEnvironmentVariable(OutputDirectoryEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(configuredOutputDirectory)) throw new BuildFailedException("Run this build or test through .agents/skills/unity-disposable-build-test so final cleanup is guaranteed.");
            string configuredFullPath = Path.GetFullPath(configuredOutputDirectory);
            string resolvedConfiguredOutputDirectory = ResolveExistingDirectoryPath(configuredFullPath);
            ValidateConfiguredOutputDirectory(resolvedConfiguredOutputDirectory, platform, scope, comparison);
            if (string.Equals(Environment.GetEnvironmentVariable(IsolatedUnityProjectEnvironmentVariable), "1", StringComparison.Ordinal))
            {
                ValidateIsolatedUnityProject(projectRoot, resolvedConfiguredOutputDirectory, comparison);
            }
            else
            {
                string cacheRoot = Path.GetFullPath(Path.Combine(projectRoot, "Cache"));
                string outputDirectory = Path.GetFullPath(Path.Combine(cacheRoot, "temp-" + platform + "-" + scope));
                if (!string.Equals(Path.GetDirectoryName(outputDirectory), cacheRoot, comparison)) throw new BuildFailedException("Disposable build output must be a direct child of the project Cache directory.");
                EnsureDirectoryExistsWithoutReparsePoint(cacheRoot, "Cache");
                EnsureDirectoryExistsWithoutReparsePoint(outputDirectory, "output directory");
                string resolvedCacheRoot = ResolveExistingDirectoryPath(cacheRoot);
                string resolvedOutputDirectory = ResolveExistingDirectoryPath(outputDirectory);
                if (!string.Equals(Path.GetDirectoryName(resolvedOutputDirectory), resolvedCacheRoot, comparison)) throw new BuildFailedException("Disposable build output must resolve to a direct child of the project Cache directory.");
                if (!string.Equals(resolvedConfiguredOutputDirectory, resolvedOutputDirectory, comparison)) throw new BuildFailedException(OutputDirectoryEnvironmentVariable + " must equal the canonical disposable directory: " + resolvedOutputDirectory);
            }
            return resolvedConfiguredOutputDirectory;
        }

        public static string PrepareOutputPath(string platform, string scope, string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || fileName == "." || fileName == ".." || fileName.IndexOf('/') >= 0 || fileName.IndexOf('\\') >= 0 || !string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal)) throw new BuildFailedException("Disposable build output must be a file or package name without directories.");
            return Path.Combine(PrepareOutputDirectory(platform, scope), fileName);
        }

        public static string GetPlatformSlug(BuildTarget target)
        {
            ServicePlatform configuredPlatform = ResolveConfiguredPlatform(target);
            return GetPlatformSlug(target, configuredPlatform);
        }

        public static string GetPlatformSlug(BuildTarget target, ServicePlatform configuredPlatform)
        {
            switch (target)
            {
                case BuildTarget.Android:
                    if (configuredPlatform != ServicePlatform.AndroidGooglePlay && configuredPlatform != ServicePlatform.AndroidAmazon && configuredPlatform != ServicePlatform.AndroidOther) break;
                    return "android";
                case BuildTarget.iOS:
                    if (configuredPlatform != ServicePlatform.IOSAppStore) break;
                    return "ios";
                case BuildTarget.StandaloneWindows64:
                    if (configuredPlatform == ServicePlatform.WindowsSteam) return "steam";
                    if (configuredPlatform == ServicePlatform.WindowsStandalone) return "windows";
                    break;
                case BuildTarget.StandaloneOSX:
                    if (configuredPlatform == ServicePlatform.MacSteam) return "steam";
                    if (configuredPlatform == ServicePlatform.MacStandalone) return "macos";
                    break;
                case BuildTarget.StandaloneLinux64:
                    if (configuredPlatform == ServicePlatform.LinuxSteam) return "steam";
                    if (configuredPlatform == ServicePlatform.LinuxStandalone) return "linux";
                    break;
                case BuildTarget.WebGL:
                    if (configuredPlatform != ServicePlatform.WebGL) break;
                    return "webgl";
            }

            throw new BuildFailedException("Disposable build target " + target + " does not match configured service platform " + configuredPlatform + ".");
        }

        private static ServicePlatform ResolveConfiguredPlatform(BuildTarget target)
        {
            ServiceBuildTarget serviceBuildTarget;
            switch (target)
            {
                case BuildTarget.Android:
                    serviceBuildTarget = ServiceBuildTarget.Android;
                    break;
                case BuildTarget.iOS:
                    serviceBuildTarget = ServiceBuildTarget.IOS;
                    break;
                case BuildTarget.StandaloneWindows64:
                    serviceBuildTarget = ServiceBuildTarget.StandaloneWindows;
                    break;
                case BuildTarget.StandaloneOSX:
                    serviceBuildTarget = ServiceBuildTarget.StandaloneMac;
                    break;
                case BuildTarget.StandaloneLinux64:
                    serviceBuildTarget = ServiceBuildTarget.StandaloneLinux;
                    break;
                case BuildTarget.WebGL:
                    serviceBuildTarget = ServiceBuildTarget.WebGL;
                    break;
                default:
                    throw new BuildFailedException("Unsupported disposable build target: " + target + ".");
            }

            return YoFaGameServicesBuildConfigurationLocator.Find().ResolvePlatform(serviceBuildTarget);
        }

        private static void ValidateConfiguredOutputDirectory(string outputDirectory, string platform, string scope, StringComparison comparison)
        {
            EnsureDirectoryExistsWithoutReparsePoint(outputDirectory, "output directory");
            string cacheRoot = Path.GetDirectoryName(outputDirectory);
            if (string.IsNullOrWhiteSpace(cacheRoot) || !string.Equals(Path.GetFileName(cacheRoot), "Cache", comparison)) throw new BuildFailedException("Disposable build output must be a direct child of a Cache directory.");
            EnsureDirectoryExistsWithoutReparsePoint(cacheRoot, "Cache");
            if (!string.Equals(Path.GetFileName(outputDirectory), "temp-" + platform + "-" + scope, StringComparison.Ordinal)) throw new BuildFailedException("Disposable build output name must match the requested platform and scope.");
            ValidateOwnerMarker(outputDirectory, platform, scope, comparison);
        }

        private static void ValidateIsolatedUnityProject(string projectRoot, string configuredOutputDirectory, StringComparison comparison)
        {
            EnsureDirectoryExistsWithoutReparsePoint(projectRoot, "isolated Unity project");
            if (!string.Equals(Path.GetFileName(projectRoot), IsolatedUnityProjectDirectoryName, StringComparison.Ordinal)) throw new BuildFailedException("The isolated Unity project must use the owner's reserved directory name.");
            string projectOwnerDirectory = Path.GetDirectoryName(projectRoot);
            if (string.IsNullOrWhiteSpace(projectOwnerDirectory)) throw new BuildFailedException("The isolated Unity project must be inside the owned disposable output.");
            EnsureDirectoryExistsWithoutReparsePoint(projectOwnerDirectory, "isolated project owner directory");
            string configuredMarkerPath = Path.Combine(configuredOutputDirectory, OwnerMarkerFileName);
            string isolatedMarkerPath = Path.Combine(projectOwnerDirectory, OwnerMarkerFileName);
            EnsureFileExistsWithoutReparsePoint(configuredMarkerPath, "configured owner marker");
            EnsureFileExistsWithoutReparsePoint(isolatedMarkerPath, "isolated owner marker");
            if (!FilesHaveIdenticalContent(configuredMarkerPath, isolatedMarkerPath)) throw new BuildFailedException("The isolated Unity project is not inside the active owned disposable output.");
            if (Application.platform != RuntimePlatform.WindowsEditor && !string.Equals(ResolveExistingDirectoryPath(projectOwnerDirectory), configuredOutputDirectory, comparison)) throw new BuildFailedException("The isolated Unity project owner directory does not match the configured disposable output.");
        }

        private static bool FilesHaveIdenticalContent(string firstPath, string secondPath)
        {
            byte[] firstContent = File.ReadAllBytes(firstPath);
            byte[] secondContent = File.ReadAllBytes(secondPath);
            if (firstContent.Length != secondContent.Length) return false;
            for (int index = 0; index < firstContent.Length; index++)
            {
                if (firstContent[index] != secondContent[index]) return false;
            }
            return true;
        }

        private static void EnsureFileExistsWithoutReparsePoint(string path, string label)
        {
            if (!File.Exists(path)) throw new BuildFailedException("Disposable build " + label + " is required: " + path);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("Disposable build " + label + " refuses a symbolic link or junction: " + path);
        }

        private static void EnsureDirectoryExistsWithoutReparsePoint(string path, string label)
        {
            if (File.Exists(path)) throw new BuildFailedException("Disposable build " + label + " is occupied by a file: " + path);
            if (!Directory.Exists(path)) throw new BuildFailedException("Disposable build " + label + " must be created by the owning wrapper before Unity starts: " + path);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("Disposable build " + label + " refuses a symbolic link or junction: " + path);
        }

        private static string ResolveExistingDirectoryPath(string directoryPath)
        {
            string fullPath = Path.GetFullPath(directoryPath);
            if (!Directory.Exists(fullPath)) throw new BuildFailedException("Disposable build owner path does not exist: " + fullPath);
            string root = Path.GetPathRoot(fullPath);
            if (string.IsNullOrWhiteSpace(root)) throw new BuildFailedException("Disposable build owner path has no filesystem root: " + fullPath);
            string resolvedPath = root;
            string relativePath = fullPath.Substring(root.Length);
            string[] segments = relativePath.Split(new char[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string segment in segments)
            {
                string exactMatch = null;
                string caseInsensitiveMatch = null;
                int caseInsensitiveMatchCount = 0;
                foreach (string existingDirectory in Directory.EnumerateDirectories(resolvedPath))
                {
                    string existingName = Path.GetFileName(existingDirectory);
                    if (string.Equals(existingName, segment, StringComparison.Ordinal))
                    {
                        exactMatch = existingDirectory;
                        break;
                    }
                    if (string.Equals(existingName, segment, StringComparison.OrdinalIgnoreCase))
                    {
                        caseInsensitiveMatch = existingDirectory;
                        caseInsensitiveMatchCount++;
                    }
                }

                if (exactMatch != null) resolvedPath = exactMatch;
                else if (caseInsensitiveMatchCount == 1) resolvedPath = caseInsensitiveMatch;
                else throw new BuildFailedException("Disposable build owner path could not be resolved to one existing directory: " + fullPath);
            }

            return Path.GetFullPath(resolvedPath);
        }

        private static void ValidateOwnerMarker(string outputDirectory, string platform, string scope, StringComparison comparison)
        {
            string ownerToken = Environment.GetEnvironmentVariable(OwnerTokenEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(ownerToken)) throw new BuildFailedException("Disposable build owner token is required from the external test wrapper.");
            string markerPath = Path.Combine(outputDirectory, OwnerMarkerFileName);
            if (!File.Exists(markerPath)) throw new BuildFailedException("Disposable build owner marker is required before Unity creates output: " + markerPath);
            if ((File.GetAttributes(markerPath) & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("Disposable build owner marker refuses a symbolic link or junction: " + markerPath);
            OwnerMarker ownerMarker;
            try
            {
                ownerMarker = JsonUtility.FromJson<OwnerMarker>(File.ReadAllText(markerPath));
            }
            catch (Exception exception)
            {
                throw new BuildFailedException("Disposable build owner marker is unreadable: " + exception.Message);
            }
            if (ownerMarker == null || ownerMarker.schema_version != 1) throw new BuildFailedException("Disposable build owner marker schema_version must equal 1.");
            if (!string.Equals(ownerMarker.token_sha256, ComputeSha256(ownerToken), StringComparison.Ordinal)) throw new BuildFailedException("Disposable build owner marker token does not match the active wrapper owner.");
            if (!string.Equals(ownerMarker.platform, platform, StringComparison.Ordinal) || !string.Equals(ownerMarker.scope, scope, StringComparison.Ordinal)) throw new BuildFailedException("Disposable build owner marker platform and scope must match the requested output.");
            string markerWorkspace;
            try
            {
                markerWorkspace = string.IsNullOrWhiteSpace(ownerMarker.workspace) ? string.Empty : ResolveExistingDirectoryPath(ownerMarker.workspace);
            }
            catch (Exception)
            {
                throw new BuildFailedException("Disposable build owner marker workspace is invalid.");
            }
            if (!string.Equals(markerWorkspace, outputDirectory, comparison)) throw new BuildFailedException("Disposable build owner marker workspace must equal the canonical output directory.");
        }

        private static string ComputeSha256(string value)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value));
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static void ValidateSlug(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new BuildFailedException("Disposable build " + label + " slug is required.");
            if (value[0] == '-' || value[value.Length - 1] == '-') throw new BuildFailedException("Disposable build " + label + " slug must not start or end with a hyphen: " + value);
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isLowercaseLetter = character >= 'a' && character <= 'z';
                bool isDigit = character >= '0' && character <= '9';
                bool isHyphen = character == '-';
                if (!isLowercaseLetter && !isDigit && !isHyphen) throw new BuildFailedException("Disposable build " + label + " slug must use lowercase ASCII letters, digits, and hyphens: " + value);
                if (isHyphen && index > 0 && value[index - 1] == '-') throw new BuildFailedException("Disposable build " + label + " slug must not contain consecutive hyphens: " + value);
            }
        }

        [Serializable]
        private sealed class OwnerMarker
        {
            public int schema_version;
            public string token_sha256;
            public string workspace;
            public string platform;
            public string scope;
        }
    }
}
