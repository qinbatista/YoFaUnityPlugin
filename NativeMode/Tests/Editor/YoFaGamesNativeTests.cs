using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using YoFaGames.Native.Editor;
#if UNITY_IOS
using UnityEditor;
using UnityEditor.iOS.Xcode;
#endif

namespace YoFaGames.Native.Tests
{
    public sealed class YoFaGamesNativeTests
    {
        // Released v1 ABI. Exercise each public call as well as checking that the list stays exhaustive.
        private static string[] Contract(string name) => File.ReadAllLines(Path.Combine(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(YoFaGamesNative).Assembly).resolvedPath, "Tests~", name));

        [SetUp] public void Reset() => YoFaGamesNative.ResetSession();

        [Test] public void PublicMethodsAndPreviewResults()
        {
            CollectionAssert.AreEquivalent(Contract("operations-v1.txt").Select(op => "YoFa" + char.ToUpperInvariant(op[0]) + op.Substring(1)),
                typeof(YoFaGamesNative).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name));
            YoFaGamesNativeResult purchase = Preview("purchase", YoFaGamesNative.YoFaPurchase("sku"));
            Assert.That(purchase.Data.productId, Is.EqualTo("sku"));
            Assert.That(purchase.Data.transactionId, Does.StartWith("preview-"));
            Assert.That(purchase.Data.receipt, Is.Null.Or.Empty);
            YoFaGamesNativeResult store = Preview("refreshStore", YoFaGamesNative.YoFaRefreshStore("sku"));
            Assert.That(store.Data.productsJson, Does.Contain("\"productId\":\"sku\""));
            Assert.That(store.Data.transactionsJson, Does.Contain(purchase.Data.transactionId));
            Preview("finishPurchase", YoFaGamesNative.YoFaFinishPurchase("sku", purchase.Data.transactionId));
            Assert.That(Preview("refreshStore", YoFaGamesNative.YoFaRefreshStore()).Data.transactionsJson, Is.EqualTo("[]"));
            Assert.That(YoFaGamesNative.YoFaFinishPurchase("sku", purchase.Data.transactionId).Result.Succeeded, Is.False);
            string player = Preview("login", YoFaGamesNative.YoFaLogin()).Data.userId;
            Assert.That(Preview("resumeSession", YoFaGamesNative.YoFaResumeSession()).Data.userId, Is.EqualTo(player));
            Assert.That(YoFaGamesNative.YoFaDeleteAccount("another-player").Result.Succeeded, Is.False);
            Preview("signOut", YoFaGamesNative.YoFaSignOut());
            Assert.That(YoFaGamesNative.YoFaLogin("platform", "existingOnly").Result.Succeeded, Is.False);
            Preview("login", YoFaGamesNative.YoFaLogin());
            Preview("deleteAccount", YoFaGamesNative.YoFaDeleteAccount(player));
            Assert.That(YoFaGamesNative.YoFaResumeSession().Result.Succeeded, Is.False);
            Assert.That(YoFaGamesNative.YoFaTrack("event").Result.Succeeded, Is.False);
            Preview("setAnalyticsConsent", YoFaGamesNative.YoFaSetAnalyticsConsent(true));
            Preview("initializeAnalytics", YoFaGamesNative.YoFaInitializeAnalytics());
            Preview("track", YoFaGamesNative.YoFaTrack("level", "{\"number\":2}"));
            Preview("flushAnalytics", YoFaGamesNative.YoFaFlushAnalytics());
            Preview("requestAnalyticsDeletion", YoFaGamesNative.YoFaRequestAnalyticsDeletion());
            Assert.That(YoFaGamesNative.YoFaFlushAnalytics().Result.Succeeded, Is.False);
            Assert.That(Preview("loadAd", YoFaGamesNative.YoFaLoadAd("ad")).Data.rewarded, Is.False);
            Assert.That(Preview("showAd", YoFaGamesNative.YoFaShowAd("ad")).Data.rewarded, Is.True);
            Assert.That(Preview("showAd", YoFaGamesNative.YoFaShowAd("banner", "banner")).Data.rewarded, Is.False);
            byte[] bytes = { 0, 255, 1 };
            string revision = Preview("save", YoFaGamesNative.YoFaSave("slot", bytes)).Data.revision;
            Assert.That(YoFaGamesNative.YoFaSave("slot", Array.Empty<byte>(), "stale").Result.Succeeded, Is.False);
            CollectionAssert.AreEqual(bytes, Convert.FromBase64String(Preview("load", YoFaGamesNative.YoFaLoad("slot")).Data.dataBase64));
            Preview("save", YoFaGamesNative.YoFaSave("slot", Array.Empty<byte>(), revision));
            Preview("deleteSave", YoFaGamesNative.YoFaDeleteSave("slot"));
            Assert.That(YoFaGamesNative.YoFaLoad("slot").Result.Succeeded, Is.False);
            Assert.That(Preview("fetchConfig", YoFaGamesNative.YoFaFetchConfig("{\"label\":\"测试\"}")).Data.valuesJson, Does.Contain("测试"));
            Preview("reportCrash", YoFaGamesNative.YoFaReportCrash("controlled nonfatal"));
        }

        [Test] public void GameSignaturesMatchReleasedV1()
        {
            List<string> signatures = new List<string>();
            foreach (MethodInfo method in typeof(YoFaGamesNative).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                Assert.That(method.ReturnType, Is.EqualTo(typeof(Task<YoFaGamesNativeResult>)));
                List<string> parameters = new List<string>();
                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    string prefix = parameter.IsDefined(typeof(ParamArrayAttribute), false) ? "params " : "";
                    string optional = parameter.HasDefaultValue ? "=" + (parameter.DefaultValue ?? "null") : "";
                    parameters.Add(prefix + parameter.ParameterType.Name + " " + parameter.Name + optional);
                }
                signatures.Add(method.Name + "(" + string.Join(", ", parameters) + ")");
            }
            CollectionAssert.AreEquivalent(Contract("game-api-v1.txt"), signatures);
        }

        [TestCase("success", YoFaGamesNativeStatus.Succeeded)]
        [TestCase("failure", YoFaGamesNativeStatus.Failed)]
        [TestCase("cancelled", YoFaGamesNativeStatus.Cancelled)]
        [TestCase("pending", YoFaGamesNativeStatus.Pending)]
        [TestCase("unknown", YoFaGamesNativeStatus.Failed)]
        public void DelayedReplacementOwnsItsRequest(string status, YoFaGamesNativeStatus expected)
        {
            List<string> ids = new List<string>();
            YoFaGamesNativeClient client = new YoFaGamesNativeClient((id, op, json) => ids.Add(id));
            Task<YoFaGamesNativeResult> payment = client.Call("purchase", new YoFaGamesNativeArguments { productId = "sku" });
            Assert.That(client.Call("purchase").Result.Succeeded, Is.False);
            Task<YoFaGamesNativeResult> account = client.Call("login");
            client.Receive(ids[1], "success", "{\"userId\":\"真实身份\"}", "");
            Assert.That(account.Result.Data.userId, Is.EqualTo("真实身份"));
            Assert.That(payment.IsCompleted, Is.False);
            client.Receive(ids[0], status, "{\"productId\":\"sku\",\"transactionId\":\"order\"}", "provider");
            client.Receive(ids[0], "placeholder", "{}", "");
            Assert.That(payment.Result.Status, Is.EqualTo(expected));
            Assert.That(payment.Result.IsPlaceholder, Is.False);
            Assert.That(payment.Result.RequestId, Is.EqualTo(ids[0]));
            Assert.That(client.Call("refreshStore").IsCompleted, Is.False);
            client.Close();
        }

        [Test] public async Task WorkerThreadReplyReachesUnityThread()
        {
            string id = null;
            YoFaGamesNativeClient client = new YoFaGamesNativeClient((request, op, json) => id = request);
            int thread = Thread.CurrentThread.ManagedThreadId;
            Task<YoFaGamesNativeResult> response = client.Call("login");
            await Task.Run(() => client.Receive(id, "success", "{\"userId\":\"account\"}", ""));
            Assert.That((await response).Data.userId, Is.EqualTo("account"));
            Assert.That(Thread.CurrentThread.ManagedThreadId, Is.EqualTo(thread));
        }

        [Test] public void BrokenBridgeAndMalformedProviderDataCannotSimulateSuccess()
        {
            YoFaGamesNativeClient broken = new YoFaGamesNativeClient((id, op, json) => throw new EntryPointNotFoundException("missing"));
            Assert.That(broken.Call("login").Result.IsPlaceholder, Is.False);
            Assert.That(broken.Call("login").Result.Succeeded, Is.False);
            string id = null;
            YoFaGamesNativeClient client = new YoFaGamesNativeClient((request, op, json) => id = request);
            Task<YoFaGamesNativeResult> purchase = client.Call("purchase", new YoFaGamesNativeArguments { productId = "wanted" });
            client.Receive(id, "success", "{\"productId\":\"other\",\"transactionId\":\"order\"}", "");
            Assert.That(purchase.Result.Succeeded, Is.False);
            Task<YoFaGamesNativeResult> login = client.Call("login");
            client.Receive(id, "success", "bad json", "");
            Assert.That(login.Result.Succeeded, Is.False);
            Task<YoFaGamesNativeResult> open = client.Call("reportCrash");
            client.Close();
            client.Receive(id, "placeholder", "{}", "");
            Assert.That(open.Result.Status, Is.EqualTo(YoFaGamesNativeStatus.Failed));
        }

        [TestCase("finishPurchase", "{\"productId\":\"sku\",\"transactionId\":\"wrong\"}")]
        [TestCase("loadAd", "{\"placementId\":\"placement\",\"rewarded\":true}")]
        [TestCase("save", "{\"slotId\":\"slot\"}")]
        [TestCase("fetchConfig", "{}")]
        public void IncompleteProviderSuccessIsRejected(string operation, string payload)
        {
            string requestId = null;
            YoFaGamesNativeClient client = new YoFaGamesNativeClient((id, op, json) => requestId = id);
            YoFaGamesNativeArguments arguments = new YoFaGamesNativeArguments { productId = "sku", transactionId = "order", placementId = "placement", slotId = "slot" };
            Task<YoFaGamesNativeResult> task = client.Call(operation, arguments);
            client.Receive(requestId, "success", payload, "");
            Assert.That(task.Result.Status, Is.EqualTo(YoFaGamesNativeStatus.Failed));
            Assert.That(task.Result.IsPlaceholder, Is.False);
        }

        [Test] public void LateGrantCannotReverseConsentWithdrawal()
        {
            List<string> ids = new List<string>();
            YoFaGamesNativeClient client = new YoFaGamesNativeClient((id, op, json) => ids.Add(id));
            Task<YoFaGamesNativeResult> grant = client.Call("setAnalyticsConsent", new YoFaGamesNativeArguments { consent = true });
            Task<YoFaGamesNativeResult> revoke = client.Call("setAnalyticsConsent", new YoFaGamesNativeArguments { consent = false });
            client.Receive(ids[1], "success", "{}", "");
            client.Receive(ids[0], "success", "{}", "");
            Assert.That(grant.Result.Succeeded && revoke.Result.Succeeded, Is.True);
            Assert.That(client.Call("initializeAnalytics").Result.Succeeded, Is.False);
            Assert.That(ids.Count, Is.EqualTo(2));
        }

        [Test] public void GradleExportPreservesEditedAdapterAndJniRules()
        {
            string path = Output("unityLibrary");
            YoFaGamesNativeExport.WriteAndroid(path);
            string adapter = Path.Combine(path, "src/main/java/com/yofagames/nativebridge/YoFaNativeAdapter.java");
            Assert.That(File.ReadAllText(adapter), Does.Contain("case \"purchase\""));
            File.AppendAllText(adapter, "\n// receiver change");
            YoFaGamesNativeExport.WriteAndroid(path);
            Assert.That(File.ReadAllText(adapter), Does.EndWith("// receiver change"));
            Assert.That(File.ReadAllLines(Path.Combine(path, "proguard-unity.txt")).Count(line => line.StartsWith("-keep ")), Is.EqualTo(2));
        }

#if UNITY_IOS
        [Test] public void XcodeExportLinksSourcesOnceAndPreservesEditedAdapter()
        {
            string path = Output("xcode");
            string projectPath = Path.Combine(path, "Unity-iPhone.xcodeproj", "project.pbxproj");
            Directory.CreateDirectory(Path.GetDirectoryName(projectPath));
            PBXProject project = new PBXProject();
            project.ReadFromString("// !$*UTF8*$!\n{ archiveVersion = 1; classes = {}; objectVersion = 46; objects = { AAAAAAAAAAAAAAAAAAAAAAAA = { isa = PBXProject; buildConfigurationList = BBBBBBBBBBBBBBBBBBBBBBBB; compatibilityVersion = \"Xcode 3.2\"; mainGroup = CCCCCCCCCCCCCCCCCCCCCCCC; targets = (); }; BBBBBBBBBBBBBBBBBBBBBBBB = { isa = XCConfigurationList; buildConfigurations = (); }; CCCCCCCCCCCCCCCCCCCCCCCC = { isa = PBXGroup; children = (); sourceTree = \"<group>\"; }; }; rootObject = AAAAAAAAAAAAAAAAAAAAAAAA; }");
            string target = project.AddTarget("UnityFramework", "framework", "com.apple.product-type.framework");
            project.AddSourcesBuildPhase(target);
            project.WriteToFile(projectPath);
            YoFaGamesNativeExport.OnPostprocessBuild(BuildTarget.iOS, path);
            string adapter = Path.Combine(path, "Libraries/YoFaNative/YoFaNativeAdapter.mm");
            File.AppendAllText(adapter, "\n// receiver change");
            YoFaGamesNativeExport.OnPostprocessBuild(BuildTarget.iOS, path);
            project.ReadFromFile(projectPath);
            foreach (string name in new[] { "YoFaNativeAdapter.mm", "YoFaNativeBridge.mm" })
            {
                string guid = project.FindFileGuidByProjectPath("Libraries/YoFaNative/" + name);
                CollectionAssert.Contains(project.GetCompileFlagsForFile(target, guid), "-fobjc-arc");
                CollectionAssert.Contains(project.GetCompileFlagsForFile(target, guid), "-fobjc-exceptions");
                Assert.That(File.ReadAllLines(projectPath).Count(line => line.Contains(name + " in Sources */ = {isa = PBXBuildFile")), Is.EqualTo(1));
            }
            Assert.That(File.ReadAllText(adapter), Does.EndWith("// receiver change"));
        }
#endif

        private static string Output(string name)
        {
            string root = Environment.GetEnvironmentVariable("YOFA_DISPOSABLE_OUTPUT_DIR");
            Assert.That(root, Is.Not.Null.And.Not.Empty, "Run through the SDK disposable Editor owner.");
            return Path.Combine(root, name);
        }

        private static YoFaGamesNativeResult Preview(string operation, Task<YoFaGamesNativeResult> task)
        {
            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.Result.IsPlaceholder && task.Result.Succeeded, Is.True, task.Result.Message);
            Assert.That(task.Result.Operation, Is.EqualTo(operation));
            return task.Result;
        }
    }
}
