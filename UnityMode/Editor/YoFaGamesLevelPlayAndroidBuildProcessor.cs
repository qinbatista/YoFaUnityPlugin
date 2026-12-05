using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    /// <summary>Excludes LevelPlay native code from Android exports whose selected providers do not include LevelPlay.</summary>
    public sealed class YoFaGamesLevelPlayAndroidBuildProcessor : IPreprocessBuildWithReport
#if UNITY_ANDROID
        , IPostGenerateGradleAndroidProject
#endif
    {
        private const string ExclusionMarker = "// YOFAGAMES LEVELPLAY PROFILE EXCLUSION";
        private const string JavaExclusion = "android.sourceSets.main.java.exclude('com/ironsource/unity/androidbridge/**')";
        private const string KotlinAlignment = "dependencies { implementation platform('org.jetbrains.kotlin:kotlin-bom:1.8.22') }";
        private const string UnityAdsArtifact = "com.unity3d.ads:unity-ads";
        private const string AdsIdentifierArtifact = "com.google.android.gms:play-services-ads-identifier";
        private const string UnityAdsDependencyAsset = "Packages/com.unity.ads/Editor/Source/Dependencies.xml";
        private static readonly string[] NativeArtifacts =
        {
            "com.unity3d.ads-mediation:mediation-sdk",
            "com.unity3d.ads-mediation:unityads-adapter",
            "com.unity3d.ads:unity-ads",
            "com.google.android.gms:play-services-ads-identifier"
        };
        private static BuildContext _activeBuild;

        public int callbackOrder => int.MaxValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            _activeBuild = null;
            if (report.summary.platform != BuildTarget.Android) return;

            IYoFaGameServicesBuildConfiguration configuration = YoFaGameServicesBuildConfigurationLocator.Find();
            ServicePlatform platform = configuration.ResolvePlatform(ServiceBuildTarget.Android);
            bool levelPlaySelected = false;
            bool unityAdsSelected = false;
            foreach (ProviderBuildSelection selection in configuration.GetProviderSelections(platform))
            {
                if (selection.Definition != null && selection.Definition.ModuleName == "Ads" && selection.Definition.ProviderName == "LevelPlay") levelPlaySelected = true;
                if (selection.Definition != null && selection.Definition.ModuleName == "Ads" && selection.Definition.ProviderName == "UnityAds") unityAdsSelected = true;
            }
            if (!levelPlaySelected) ValidateDisabledNativeInitialization();
            string unityAdsDependency = unityAdsSelected && !levelPlaySelected ? ReadUnityAdsDependency() : null;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            bool isExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            string gradleRoot = report.summary.outputPath;
            if (!isExport)
            {
                ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
                string backendDirectory = backend == ScriptingImplementation.IL2CPP ? "IL2CPP" : backend == ScriptingImplementation.Mono2x ? "Mono2x" : throw new BuildFailedException("Unsupported Android scripting backend for generated Gradle filtering.");
                gradleRoot = Path.Combine(projectRoot, "Library", "Bee", "Android", "Prj", backendDirectory, "Gradle");
            }
            _activeBuild = new BuildContext(projectRoot, gradleRoot, report.summary.platform, isExport, levelPlaySelected, unityAdsSelected, unityAdsDependency);
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            BuildContext context = _activeBuild;
            _activeBuild = null;
            if (context == null) throw new BuildFailedException("LevelPlay native filtering requires the active Unity Android build report.");
            ProcessExport(context.ProjectRoot, context.ExportRoot, path, context.Target, context.IsExport, context.LevelPlaySelected, context.UnityAdsSelected, context.UnityAdsDependency);
        }

        internal static void ProcessExport(string projectRoot, string exportRoot, string unityLibraryPath, BuildTarget target, bool isExport, bool levelPlaySelected, bool unityAdsSelected = false, string unityAdsDependency = null)
        {
            if (levelPlaySelected) return;
            if (target != BuildTarget.Android) throw new BuildFailedException("LevelPlay native filtering requires an Android Gradle project.");

            StringComparison comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            string source = NormalizePath(projectRoot);
            string exported = NormalizePath(exportRoot);
            string library = NormalizePath(unityLibraryPath);
            if (!isExport)
            {
                string generatedProjects = Path.Combine(source, "Library", "Bee", "Android", "Prj");
                if (!string.Equals(exported, Path.Combine(generatedProjects, "IL2CPP", "Gradle"), comparison) && !string.Equals(exported, Path.Combine(generatedProjects, "Mono2x", "Gradle"), comparison)) throw new BuildFailedException("The packaged Android callback must use this Unity project's generated Gradle root.");
            }
            if (!string.Equals(library, Path.Combine(exported, "unityLibrary"), comparison)) throw new BuildFailedException("The Android callback path does not belong to this build report's exported unityLibrary.");
            if (string.Equals(source, exported, comparison)) throw new BuildFailedException("The Android export cannot replace the Unity source project.");
            foreach (string protectedRoot in new[] { "Assets", "Packages", "ProjectSettings" })
            {
                string protectedPath = Path.Combine(source, protectedRoot);
                if (string.Equals(exported, protectedPath, comparison) || exported.StartsWith(protectedPath + Path.DirectorySeparatorChar, comparison)) throw new BuildFailedException("The Android export cannot modify a protected Unity source directory.");
            }

            string gradlePath = Path.Combine(library, "build.gradle");
            string launcherPath = Path.Combine(exported, "launcher", "build.gradle");
            foreach (string requiredPath in new[] { Path.Combine(exported, "settings.gradle"), Path.Combine(exported, "build.gradle"), launcherPath, gradlePath, Path.Combine(library, "src", "main", "AndroidManifest.xml") }) ValidateRegularFile(requiredPath);
            byte[] original = File.ReadAllBytes(gradlePath);
            bool hasBom = original.Length >= 3 && original[0] == 0xef && original[1] == 0xbb && original[2] == 0xbf;
            UTF8Encoding encoding = new UTF8Encoding(false, true);
            string gradle = encoding.GetString(original, hasBom ? 3 : 0, original.Length - (hasBom ? 3 : 0));
            string launcher = File.ReadAllText(launcherPath);
            if (!gradle.Contains("com.android.library") || !launcher.Contains("com.android.application")) throw new BuildFailedException("The Android export does not contain the expected library and launcher modules.");
            XmlDocument manifest = new XmlDocument { XmlResolver = null };
            manifest.Load(Path.Combine(library, "src", "main", "AndroidManifest.xml"));
            if (manifest.DocumentElement == null || manifest.DocumentElement.Name != "manifest") throw new BuildFailedException("The Android export has no valid library manifest.");

            if (unityAdsSelected && (string.IsNullOrWhiteSpace(unityAdsDependency) || !Regex.IsMatch(unityAdsDependency, "^" + Regex.Escape(UnityAdsArtifact) + ":[0-9A-Za-z_.+,\\[\\]()-]+$"))) throw new BuildFailedException("Unity Ads filtering requires the selected official package's native dependency.");
            int officialUnityAdsCount = 0;
            foreach (string artifact in NativeArtifacts)
            {
                if (launcher.Contains(artifact + ":")) throw new BuildFailedException("A LevelPlay dependency exists outside the expected unityLibrary owner: " + artifact);
                string pattern = "^(?<indent>[ \\t]*)(?<disabled>//[ \\t]*)?implementation[ \\t]+(?<quote>['\\\"])(?<dependency>" + Regex.Escape(artifact) + ":[^'\\\"\\r\\n]+)\\k<quote>[ \\t]*;?[ \\t]*(?://[^\\r\\n]*)?(?:\\r?\\n|$)";
                if (Regex.Replace(gradle, pattern, string.Empty, RegexOptions.Multiline).Contains(artifact + ":")) throw new BuildFailedException("Unrecognized LevelPlay Gradle dependency syntax: " + artifact);
                gradle = Regex.Replace(gradle, pattern, match =>
                {
                    if (!unityAdsSelected) return string.Empty;
                    if (artifact == AdsIdentifierArtifact) return match.Value;
                    if (artifact != UnityAdsArtifact) return string.Empty;
                    if (Regex.IsMatch(match.Value, "//[ \\t]*" + Regex.Escape(UnityAdsDependencyAsset) + ":[0-9]+[ \\t]*(?:\\r?\\n|$)"))
                    {
                        if (match.Groups["dependency"].Value != unityAdsDependency) throw new BuildFailedException("The exported Unity Ads dependency differs from its selected official package.");
                        officialUnityAdsCount++;
                        // EDM may comment this official range when a disabled LevelPlay adapter overrides it.
                        return match.Groups["disabled"].Success ? match.Value.Remove(match.Groups["indent"].Length, match.Groups["disabled"].Length) : match.Value;
                    }
                    if (!Regex.IsMatch(match.Value, "//[ \\t]*Assets/LevelPlay/Editor/[^\\r\\n]+\\.xml:[0-9]+[ \\t]*(?:\\r?\\n|$)")) throw new BuildFailedException("A Unity Ads override has no recognized LevelPlay dependency owner.");
                    return string.Empty;
                }, RegexOptions.Multiline);
            }
            if (unityAdsSelected && officialUnityAdsCount != 1) throw new BuildFailedException("The Android export must contain exactly one dependency from the selected official Unity Ads package.");

            string newline = gradle.Contains("\r\n") ? "\r\n" : "\n";
            // App UI requests older jdk7/jdk8 jars; Kotlin 1.8 merged their classes into stdlib.
            string exclusion = ExclusionMarker + newline + JavaExclusion + newline + KotlinAlignment + newline;
            if (gradle.Contains(ExclusionMarker))
            {
                if (gradle.IndexOf(ExclusionMarker, StringComparison.Ordinal) != gradle.LastIndexOf(ExclusionMarker, StringComparison.Ordinal) || !gradle.Contains(exclusion)) throw new BuildFailedException("The existing LevelPlay Java exclusion is malformed.");
            }
            else
            {
                if (!gradle.EndsWith("\n", StringComparison.Ordinal)) gradle += newline;
                gradle += newline + exclusion;
            }
            byte[] body = encoding.GetBytes(gradle);
            byte[] updated = new byte[body.Length + (hasBom ? 3 : 0)];
            if (hasBom) Array.Copy(original, updated, 3);
            Array.Copy(body, 0, updated, hasBom ? 3 : 0, body.Length);
            if (BytesEqual(original, updated)) return;

            // Only this build report's generated Gradle file changes; source SDK assets remain available to Ads builds.
            ValidateRegularFile(gradlePath);
            if (!BytesEqual(original, File.ReadAllBytes(gradlePath))) throw new BuildFailedException("The Android Gradle file changed during LevelPlay filtering.");
            File.WriteAllBytes(gradlePath, updated);
        }

        private static void ValidateDisabledNativeInitialization()
        {
            UnityEngine.Object settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/LevelPlay/Resources/LevelPlayMediationSettings.asset");
            if (settings == null) return;
            SerializedObject serialized = new SerializedObject(settings);
            foreach (string name in new[] { "EnableIronsourceSDKInitAPI", "EnableAdapterDebug", "EnableIntegrationHelper" })
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property == null || property.boolValue) throw new BuildFailedException("A build without LevelPlay cannot enable its automatic native operation: " + name);
            }
        }

        private static string ReadUnityAdsDependency()
        {
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(UnityAdsDependencyAsset);
            if (package == null || package.name != "com.unity.ads" || package.source != PackageSource.Registry) throw new BuildFailedException("Unity Ads requires its registered official UPM package dependency source.");
            string path = Path.Combine(package.resolvedPath, "Editor", "Source", "Dependencies.xml");
            ValidateRegularFile(path);
            XmlDocument document = new XmlDocument { XmlResolver = null };
            document.Load(path);
            XmlNodeList dependencies = document.SelectNodes("/dependencies/androidPackages/androidPackage");
            if (dependencies == null || dependencies.Count != 1) throw new BuildFailedException("The official Unity Ads Android dependency source has an unexpected package set.");
            return dependencies[0].Attributes?["spec"]?.Value;
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new BuildFailedException("The Android build owner requires an absolute export path.");
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static void ValidateRegularFile(string path)
        {
            FileInfo file = new FileInfo(path);
            if (!file.Exists || file.Length > 2 * 1024 * 1024) throw new BuildFailedException("The Android export contains a missing or oversized required file: " + file.Name);
            FileSystemInfo current = file;
            while (current != null)
            {
                if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new BuildFailedException("The Android export refuses linked files or directories.");
                current = current is FileInfo currentFile ? currentFile.Directory : ((DirectoryInfo)current).Parent;
            }
        }

        private static bool BytesEqual(byte[] first, byte[] second)
        {
            if (first.Length != second.Length) return false;
            for (int index = 0; index < first.Length; index++) if (first[index] != second[index]) return false;
            return true;
        }

        private sealed class BuildContext
        {
            public string ProjectRoot { get; }
            public string ExportRoot { get; }
            public BuildTarget Target { get; }
            public bool IsExport { get; }
            public bool LevelPlaySelected { get; }
            public bool UnityAdsSelected { get; }
            public string UnityAdsDependency { get; }

            public BuildContext(string projectRoot, string exportRoot, BuildTarget target, bool isExport, bool levelPlaySelected, bool unityAdsSelected, string unityAdsDependency)
            {
                ProjectRoot = projectRoot;
                ExportRoot = exportRoot;
                Target = target;
                IsExport = isExport;
                LevelPlaySelected = levelPlaySelected;
                UnityAdsSelected = unityAdsSelected;
                UnityAdsDependency = unityAdsDependency;
            }
        }
    }
}
