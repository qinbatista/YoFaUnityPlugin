using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif
#if UNITY_IOS
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
#endif

[assembly: InternalsVisibleTo("YoFaGames.Native.Tests.Editor")]

namespace YoFaGames.Native.Editor
{
    [InitializeOnLoad]
    public sealed class YoFaGamesNativeExport : IPreprocessBuildWithReport
#if UNITY_ANDROID
        , IPostGenerateGradleAndroidProject
#endif
    {
        private const string Conflict = "Both YoFa SDK modes are installed. Confirm Unity or Native mode with the game owner, then remove the other integration.";
        private const string JavaPackage = "src/main/java/com/yofagames/nativebridge";
        private const string JniKeep = "-keep class com.yofagames.nativebridge.YoFaNativeBridge { *; }";
        private const string ListenerKeep = "-keep interface com.yofagames.nativebridge.YoFaNativeBridge$Listener { *; }";

        static YoFaGamesNativeExport()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode || !HasUnityMode()) return;
                UnityEngine.Debug.LogError(Conflict);
                EditorApplication.isPlaying = false;
            };
        }

        public int callbackOrder => 100;

        private static bool HasUnityMode() =>
            CompilationPipeline.GetAssemblies(AssembliesType.Player).Any(assembly => assembly.name == "YoFaGameServices.Core");

        public void OnPreprocessBuild(BuildReport report)
        {
            if (HasUnityMode()) throw new BuildFailedException(Conflict);
        }

        private static void CopySource(string platform, string name, string destination, bool editable)
        {
            string source = Path.Combine(PackageInfo.FindForAssembly(typeof(YoFaGamesNativeExport).Assembly).resolvedPath, "Templates~", platform, name);
            string target = Path.Combine(destination, name);
            if (editable && File.Exists(target)) return;
            Directory.CreateDirectory(destination);
            File.Copy(source, target, !editable);
        }

#if UNITY_ANDROID
        public void OnPostGenerateGradleAndroidProject(string path) => WriteAndroid(path);
#endif

        internal static void WriteAndroid(string unityLibrary)
        {
            string destination = Path.Combine(unityLibrary, JavaPackage);
            CopySource("Android", "YoFaNativeBridge.java", destination, false);
            CopySource("Android", "YoFaNativeAdapter.java", destination, true);
            string rules = Path.Combine(unityLibrary, "proguard-unity.txt");
            string[] existing = File.Exists(rules) ? File.ReadAllLines(rules) : Array.Empty<string>();
            foreach (string rule in new[] { JniKeep, ListenerKeep })
                if (!existing.Contains(rule)) File.AppendAllText(rules, Environment.NewLine + rule + Environment.NewLine);
        }

#if UNITY_IOS
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string projectPath = PBXProject.GetPBXProjectPath(path);
            PBXProject project = new PBXProject();
            project.ReadFromFile(projectPath);
            string targetGuid = project.GetUnityFrameworkTargetGuid();
            if (string.IsNullOrEmpty(targetGuid)) throw new BuildFailedException("The export has no UnityFramework target.");
            foreach (string name in new[] { "YoFaNativeAdapter.h", "YoFaNativeBridge.mm", "YoFaNativeAdapter.mm" })
            {
                const string directory = "Libraries/YoFaNative";
                CopySource("iOS", name, Path.Combine(path, directory), name == "YoFaNativeAdapter.mm");
                string relative = directory + "/" + name;
                string guid = project.FindFileGuidByProjectPath(relative);
                if (string.IsNullOrEmpty(guid)) guid = project.AddFile(relative, relative, PBXSourceTree.Source);
                if (name.EndsWith(".mm", StringComparison.Ordinal))
                {
                    List<string> flags = project.GetCompileFlagsForFile(targetGuid, guid);
                    if (flags == null) project.AddFileToBuildWithFlags(targetGuid, guid, "-fobjc-arc -fobjc-exceptions");
                    else
                    {
                        if (!flags.Contains("-fobjc-arc")) flags.Add("-fobjc-arc");
                        if (!flags.Contains("-fobjc-exceptions")) flags.Add("-fobjc-exceptions");
                        project.SetCompileFlagsForFile(targetGuid, guid, flags);
                    }
                }
            }
            project.WriteToFile(projectPath);
        }
#endif
    }
}
