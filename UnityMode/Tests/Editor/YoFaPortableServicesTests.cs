using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.TestTools;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.Ads;
using YoFaUnityPlugin.YoFaGameServices.Authentication;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace YoFaUnityPlugin.Tests
{
    public sealed class YoFaPortableServicesTests
    {
        [Test]
        public void ResolvesOfficialSdksAndMobileProviderDefaults()
        {
            Assert.That(PackageInfo.FindForAssembly(typeof(Unity.Services.LevelPlay.LevelPlay).Assembly).name, Is.EqualTo("com.unity.services.levelplay"));
            Assert.That(PackageInfo.FindForAssembly(typeof(UnityIAPServices).Assembly).name, Is.EqualTo("com.unity.purchasing"));
            Assert.That(PackageInfo.FindForAssembly(typeof(AuthenticationService).Assembly).name, Is.EqualTo("com.unity.services.authentication"));
            YoFaGameServicesPlatformConfiguration row = new YoFaGameServicesPlatformConfiguration(ServicePlatform.AndroidGooglePlay);
            Assert.That(row.InAppPurchaseProvider, Is.EqualTo("UnityInAppPurchase"));
            Assert.That(row.AdsProvider, Is.EqualTo("LevelPlay"));
            Assert.That(row.AuthenticationProvider, Is.EqualTo("UnityAuthentication"));
            Assert.That(new YoFaGameServicesPlatformConfiguration(ServicePlatform.AndroidOther).InAppPurchaseProvider, Is.EqualTo("None"));
        }

        [Test, Timeout(30000)]
        public async Task ReceiverAdapterReplacesOnlyTheSelectedAdPlacementProvider()
        {
            if (Environment.GetEnvironmentVariable("YOFA_TEST_CHANNEL_ADS") != "1")
                Assert.Ignore("Requires the isolated receiver's custom ad adapter.");
            YoFaGameServicesProjectConfiguration.TryLoad(out YoFaGameServicesProjectConfiguration original);
            YoFaGameServicesProjectConfiguration configuration = ScriptableObject.CreateInstance<YoFaGameServicesProjectConfiguration>();
            try
            {
                SerializedObject serialized = new SerializedObject(configuration);
                SerializedProperty placement = serialized.FindProperty("_adsPlacements").GetArrayElementAtIndex(0);
                placement.FindPropertyRelative("_placementId").stringValue = "receiver-placement";
                SerializedProperty row = serialized.FindProperty("_platforms").GetArrayElementAtIndex(0);
                Assert.That(configuration.Platforms[0].Platform, Is.EqualTo(ServicePlatform.Editor));
                foreach (string provider in new[] { "Fake", "Custom" })
                {
                    row.FindPropertyRelative("_adsProvider").stringValue = provider;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AdShowResult result = await Show("receiver-placement");
                    Assert.That(result.PlacementId, Is.EqualTo("receiver-placement"));
                    Assert.That(result.State, Is.EqualTo(provider == "Custom" ? AdShowState.Skipped : AdShowState.Shown));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(configuration);
                YoFaGameServicesProjectConfiguration.CacheLoadedAsset(original);
            }
        }

        private static async Task<AdShowResult> Show(string placementId)
        {
            TaskCompletionSource<AdShowResult> completion = new TaskCompletionSource<AdShowResult>();
            Action<AdShowResult> listener = result => completion.TrySetResult(result);
            YoFaGamesAdsController.Instance.ShowCompleted += listener;
            try
            {
                YoFaGamesAdsController.Instance.Show(placementId);
                return await completion.Task;
            }
            finally
            {
                YoFaGamesAdsController.Instance.ShowCompleted -= listener;
            }
        }

        [UnityTest]
        public IEnumerator UnitySignInReturnsTheSamePlayerAsTheOfficialSdk()
        {
            if (Environment.GetEnvironmentVariable("YOFA_TEST_LIVE_SIGN_IN") != "1")
                Assert.Ignore("Requires a linked test project and authorization to sign in.");
            yield return new EnterPlayMode();
            yield return SignInWithUnity();
            yield return new ExitPlayMode();
        }

        private static IEnumerator SignInWithUnity()
        {
            YoFaGameServicesProjectConfiguration.TryLoad(out YoFaGameServicesProjectConfiguration original);
            YoFaGameServicesProjectConfiguration configuration = ScriptableObject.CreateInstance<YoFaGameServicesProjectConfiguration>();
            SerializedObject serialized = new SerializedObject(configuration);
            serialized.FindProperty("_environmentMode").enumValueIndex = (int)YoFaGameServicesEnvironmentMode.Debug;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            YoFaGamesAuthenticationController facade = YoFaGamesAuthenticationController.Instance;
            YoFaGamesAuthenticationLoginCompletedEventArgs response = null;
            Action<YoFaGamesAuthenticationLoginCompletedEventArgs> listener = result => response = result;
            facade.LoginCompleted += listener;
            try
            {
                facade.Login(YoFaGamesAuthenticationProvider.Unity);
                float deadline = Time.realtimeSinceStartup + 60f;
                while (response == null && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(response, Is.Not.Null, "Timed out waiting for Unity Authentication.");
                Assert.That(response.Result.Succeeded, Is.True, response.Result.Message);
                Assert.That(UnityServices.State, Is.EqualTo(ServicesInitializationState.Initialized));
                Assert.That(AuthenticationService.Instance.IsSignedIn, Is.True);
                Assert.That(facade.UserId, Is.Not.Empty);
                Assert.That(facade.UserId, Is.EqualTo(AuthenticationService.Instance.PlayerId));
            }
            finally
            {
                facade.LoginCompleted -= listener;
                UnityEngine.Object.DestroyImmediate(configuration);
                YoFaGameServicesProjectConfiguration.CacheLoadedAsset(original);
            }
        }
    }
}
