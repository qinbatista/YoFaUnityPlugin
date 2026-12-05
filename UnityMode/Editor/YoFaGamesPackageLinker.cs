using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.UnityLinker;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    public sealed class YoFaGamesPackageLinker : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(YoFaGamesPackageLinker).Assembly);
            return package == null ? null : Path.Combine(package.resolvedPath, "Runtime", "_Core", "link.xml");
        }
    }
}
