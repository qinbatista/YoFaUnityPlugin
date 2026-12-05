using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    /// <summary>One source-controlled, game-owned asset containing primitive values only; optional modules translate their own rows.</summary>
    [CreateAssetMenu(fileName = AssetFileName, menuName = "YoFaGameServices/Project Configuration")]
    public sealed partial class YoFaGameServicesProjectConfiguration : ScriptableObject
    {
        public const string AssetFileName = "YoFaGameServicesProjectConfiguration";
        public const string AssetPath = "Assets/Scripts/YoFaGameServices/" + AssetFileName + ".asset";
        private static YoFaGameServicesProjectConfiguration _cached;

        [SerializeField] private string _gameName = string.Empty;
        [SerializeField] private YoFaGameServicesEnvironmentMode _environmentMode = YoFaGameServicesEnvironmentMode.Production;
        [Tooltip("Require yofa-gameservices.json in the native player. Enable before handing off an Android/Xcode project.")]
        [SerializeField] private bool _nativeConfigurationRequired;
        [NonSerialized] private string _nativeUnityEnvironmentName;
        [HideInInspector]
        [SerializeField] private ServiceDistributionChannel _distributionChannel = ServiceDistributionChannel.Default;
        [FormerlySerializedAs("_unityChannelConfiguration")]
        [SerializeField] private YoFaGameServicesChannelConfiguration _channelConfiguration = new YoFaGameServicesChannelConfiguration();

        [FormerlySerializedAs("_channel")]
        [SerializeField] private YoFaGameServicesChannel _analyticsChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private List<string> _analyticsEvents = new List<string> { string.Empty };

        [SerializeField] private YoFaGameServicesChannel _inAppPurchaseChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private YoFaGameServicesInAppPurchaseWalletBackend _inAppPurchaseWalletBackend = YoFaGameServicesInAppPurchaseWalletBackend.UnityEconomy;
        [SerializeField] private string _inAppPurchaseReceiverBackendId = string.Empty;
        // Explicit iOS wallet routing belongs to this game; empty values preserve the shared defaults.
        [SerializeField] private string _iosInAppPurchaseReceiverBackendId = string.Empty;
        [SerializeField] private string _iosUnityEnvironmentName = string.Empty;
        [SerializeField] private List<YoFaGameServicesInAppPurchaseProductConfiguration> _inAppPurchaseProducts = new List<YoFaGameServicesInAppPurchaseProductConfiguration> { new YoFaGameServicesInAppPurchaseProductConfiguration() };

        [SerializeField] private YoFaGameServicesChannel _adsChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private List<YoFaGameServicesAdsPlacementConfiguration> _adsPlacements = new List<YoFaGameServicesAdsPlacementConfiguration> { new YoFaGameServicesAdsPlacementConfiguration() };

        [HideInInspector]
        [SerializeField] private List<YoFaGameServicesPlatformConfiguration> _platforms = CreatePlatformRows();

        [SerializeField] private YoFaGameServicesChannel _cloudSaveChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private List<YoFaGameServicesCloudSaveTestConfiguration> _cloudSaveTests = new List<YoFaGameServicesCloudSaveTestConfiguration> { new YoFaGameServicesCloudSaveTestConfiguration() };
        [SerializeField] private YoFaGameServicesChannel _crashReportingChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private YoFaGameServicesChannel _authenticationChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private YoFaGameServicesChannel _remoteConfigChannel = YoFaGameServicesChannel.Unity;
        [SerializeField] private List<YoFaGameServicesRemoteConfigTestConfiguration> _remoteConfigTests = new List<YoFaGameServicesRemoteConfigTestConfiguration> { new YoFaGameServicesRemoteConfigTestConfiguration() };
        [SerializeField] private List<string> _controlledNonFatalMessages = new List<string> { string.Empty };

        public string GameName => _gameName ?? string.Empty;
        public YoFaGameServicesEnvironmentMode EnvironmentMode => _environmentMode;
        public bool NativeConfigurationRequired => _nativeConfigurationRequired;
        public ServiceEnvironment RuntimeEnvironment
        {
            get
            {
                if (!string.IsNullOrEmpty(_nativeUnityEnvironmentName)) return _nativeUnityEnvironmentName == "production" ? ServiceEnvironment.Production : ServiceEnvironment.Development;
#if UNITY_IOS
                if (!string.IsNullOrEmpty(_iosUnityEnvironmentName)) return _iosUnityEnvironmentName == "production" ? ServiceEnvironment.Production : ServiceEnvironment.Development;
#endif
                return _environmentMode == YoFaGameServicesEnvironmentMode.Debug ? ServiceEnvironment.Development : ServiceEnvironment.Production;
            }
        }
        public ServiceDistributionChannel DistributionChannel => _distributionChannel;
        public YoFaGameServicesChannelConfiguration ChannelConfiguration => _channelConfiguration;
        public YoFaGameServicesConfigurationChannel ChannelConfigurationSelection => _channelConfiguration == null ? YoFaGameServicesConfigurationChannel.Unity : _channelConfiguration.SelectedChannel;
        public string UnityCloudProjectId => _channelConfiguration == null ? string.Empty : _channelConfiguration.UnityCloudProjectId;
        public bool UsesUnityChannelConfiguration => UsesUnityChannel(GetInstalledModules());
        public string AnalyticsProvider => GetChannel(GameServiceModule.Analytics) == YoFaGameServicesChannel.Unity ? "UnityAnalytics" : string.Empty;
        public string UnityEnvironmentName
        {
            get
            {
                if (!string.IsNullOrEmpty(_nativeUnityEnvironmentName)) return _nativeUnityEnvironmentName;
#if UNITY_IOS
                if (!string.IsNullOrEmpty(_iosUnityEnvironmentName)) return _iosUnityEnvironmentName;
#endif
                return EnvironmentMode == YoFaGameServicesEnvironmentMode.Debug ? "stage" : "production";
            }
        }
        public string AnalyticsEnvironment => UnityEnvironmentName;
        public string AnalyticsProviderValue => string.Empty;
        public IReadOnlyList<string> AnalyticsEvents => _analyticsEvents;
        public IReadOnlyList<YoFaGameServicesInAppPurchaseProductConfiguration> InAppPurchaseProducts => _inAppPurchaseProducts;
        public YoFaGameServicesInAppPurchaseWalletBackend InAppPurchaseWalletBackend
        {
            get
            {
#if UNITY_IOS
                if (!string.IsNullOrEmpty(_iosInAppPurchaseReceiverBackendId)) return YoFaGameServicesInAppPurchaseWalletBackend.ReceiverServer;
#endif
                return _inAppPurchaseWalletBackend;
            }
        }
        public string InAppPurchaseReceiverBackendId
        {
            get
            {
#if UNITY_IOS
                if (!string.IsNullOrEmpty(_iosInAppPurchaseReceiverBackendId)) return _iosInAppPurchaseReceiverBackendId;
#endif
                return _inAppPurchaseReceiverBackendId ?? string.Empty;
            }
        }
        public IReadOnlyList<YoFaGameServicesAdsPlacementConfiguration> AdsPlacements => _adsPlacements;
        public IReadOnlyList<YoFaGameServicesPlatformConfiguration> Platforms => _platforms;
        public IReadOnlyList<YoFaGameServicesCloudSaveTestConfiguration> CloudSaveTests => _cloudSaveTests;
        public IReadOnlyList<YoFaGameServicesRemoteConfigTestConfiguration> RemoteConfigTests => _remoteConfigTests;
        public IReadOnlyList<string> ControlledNonFatalMessages => _controlledNonFatalMessages;

        private void OnEnable()
        {
            _cached = this;
        }

        public static bool TryLoad(out YoFaGameServicesProjectConfiguration configuration)
        {
            configuration = _cached;
#if UNITY_EDITOR
            string[] assetGuids = UnityEditor.AssetDatabase.FindAssets("t:YoFaGameServicesProjectConfiguration", new[] { "Assets" });
            if (assetGuids.Length > 1) throw new InvalidOperationException("Exactly one YoFaGameServices project configuration asset is allowed. Remove the extra imported sample configuration.");
            if (configuration == null)
            {
                if (assetGuids.Length == 1) configuration = UnityEditor.AssetDatabase.LoadAssetAtPath<YoFaGameServicesProjectConfiguration>(UnityEditor.AssetDatabase.GUIDToAssetPath(assetGuids[0]));
                if (configuration != null) _cached = configuration;
            }
#endif
            return configuration != null;
        }

        public static void CacheLoadedAsset(YoFaGameServicesProjectConfiguration configuration)
        {
            _cached = configuration;
        }

        public static YoFaGameServicesProjectConfiguration LoadRequired()
        {
            YoFaGameServicesProjectConfiguration configuration;
            if (TryLoad(out configuration))
            {
#if !UNITY_EDITOR
                return YoFaGamesNativeConfiguration.LoadForPlayer(configuration);
#else
                return configuration;
#endif
            }
            throw new InvalidOperationException("Missing preloaded YoFaGameServices project configuration asset. Run YoFaGameServices > Create or Validate Project Configuration.");
        }

        public static void ClearCachedAsset()
        {
            _cached = null;
        }

        internal void ApplyNativeValues(YoFaGamesNativeConfigurationDocument document)
        {
            _gameName = document.gameName;
            _nativeUnityEnvironmentName = document.environmentName;
            _environmentMode = document.environmentName == "production" ? YoFaGameServicesEnvironmentMode.Production : YoFaGameServicesEnvironmentMode.Debug;
            _channelConfiguration.SetNativeLevelPlayKeys(document.levelPlayIOSAppKey, document.levelPlayAndroidAppKey);
            foreach (YoFaGameServicesPlatformConfiguration platform in _platforms)
            {
                if (platform.Platform == ServicePlatform.IOSAppStore || platform.Platform == ServicePlatform.AndroidGooglePlay || platform.Platform == ServicePlatform.AndroidAmazon || platform.Platform == ServicePlatform.AndroidOther)
                    platform.SetNativeEnvironment(document.environmentName, document.remoteConfigEnvironmentId);
            }
            for (int index = 0; index < _inAppPurchaseProducts.Count; index++)
                _inAppPurchaseProducts[index].SetNativeStoreIds(document.products[index].appleProductId, document.products[index].googlePlayProductId);
            for (int index = 0; index < _adsPlacements.Count; index++)
                _adsPlacements[index].SetNativeUnits(document.adsPlacements[index].appleUnitId, document.adsPlacements[index].googlePlayUnitId);
            _analyticsEvents = new List<string>(document.analyticsEvents);
        }

        public YoFaGameServicesChannel GetChannel(GameServiceModule module)
        {
            switch (module)
            {
                case GameServiceModule.Analytics: return _analyticsChannel;
                case GameServiceModule.IAP: return _inAppPurchaseChannel;
                case GameServiceModule.Ads: return _adsChannel;
                case GameServiceModule.CloudSave: return _cloudSaveChannel;
                case GameServiceModule.CrashReporting: return _crashReportingChannel;
                case GameServiceModule.Authentication: return _authenticationChannel;
                case GameServiceModule.RemoteConfig: return _remoteConfigChannel;
                default: throw new ArgumentOutOfRangeException(nameof(module), module, "Unknown game-service module.");
            }
        }

        public YoFaGameServicesPlatformConfiguration GetPlatform(ServicePlatform platform)
        {
            foreach (YoFaGameServicesPlatformConfiguration configuredPlatform in _platforms)
            {
                if (configuredPlatform.Platform == platform) return configuredPlatform;
            }

            throw new InvalidOperationException("The project configuration has no provider row for " + platform + ".");
        }

        private static IReadOnlyList<GameServiceModule> GetInstalledModules()
        {
            List<GameServiceModule> modules = new List<GameServiceModule>();
            foreach (IYoFaGameServicesModuleContributor contributor in YoFaGameServicesModuleRegistry.GetContributors()) modules.Add(contributor.Module);
            return modules.AsReadOnly();
        }

        private bool UsesUnityChannel(IReadOnlyList<GameServiceModule> modules)
        {
            foreach (GameServiceModule module in modules)
            {
                if (GetChannel(module) == YoFaGameServicesChannel.Unity) return true;
            }
            return false;
        }

        private static List<YoFaGameServicesPlatformConfiguration> CreatePlatformRows()
        {
            return new List<YoFaGameServicesPlatformConfiguration>
            {
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.Editor),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.IOSAppStore),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.AndroidGooglePlay),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.AndroidAmazon),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.AndroidOther),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.WindowsSteam),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.MacSteam),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.LinuxSteam),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.WindowsStandalone),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.MacStandalone),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.LinuxStandalone),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.WebGL),
                new YoFaGameServicesPlatformConfiguration(ServicePlatform.Custom)
            };
        }
    }
}
