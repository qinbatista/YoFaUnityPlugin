using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Serialization;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    public enum YoFaGameServicesEnvironmentMode
    {
        Production,
        Debug
    }

    public enum YoFaGameServicesInAppPurchaseWalletBackend
    {
        UnityEconomy,
        ReceiverServer
    }

    public enum YoFaGameServicesChannel
    {
        Unity,
        AppleAppStore,
        GooglePlay,
        AmazonAppstore,
        LevelPlay,
        Steam,
        Custom
    }

    public enum YoFaGameServicesConfigurationChannel
    {
        Unity,
        AppleAppStore,
        GooglePlay,
        AmazonAppstore,
        LevelPlay,
        Steam,
        Custom
    }

    public enum YoFaGameServicesCurrency
    {
        USD
    }

    public enum YoFaGameServicesInAppPurchaseProductKind
    {
        Consumable,
        NonConsumable,
        Subscription
    }

    public enum YoFaGameServicesAdFormat
    {
        Rewarded,
        Interstitial,
        Banner,
        MediumRectangle
    }

    public enum YoFaGameServicesAdPlacementPurpose
    {
        RewardedCoins,
        RewardedGems,
        Interstitial,
        Banner,
        MediumRectangle,
        Custom
    }

    [Serializable]
    public sealed class YoFaGameServicesChannelValueConfiguration
    {
        [SerializeField] private string _key = string.Empty;
        [SerializeField] private string _value = string.Empty;

        public YoFaGameServicesChannelValueConfiguration()
        {
        }

        public YoFaGameServicesChannelValueConfiguration(string key)
        {
            _key = key;
        }

        internal YoFaGameServicesChannelValueConfiguration(string key, string value)
        {
            _key = key;
            _value = value;
        }

        public string Key => _key ?? string.Empty;
        public string Value => _value ?? string.Empty;
    }

    [Serializable]
    public sealed class YoFaGameServicesChannelConfiguration
    {
        [SerializeField] private YoFaGameServicesConfigurationChannel _selectedChannel = YoFaGameServicesConfigurationChannel.Unity;
        [FormerlySerializedAs("_cloudProjectId")]
        [SerializeField] private string _unityCloudProjectId = string.Empty;
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _appleAppStoreValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("App ID") };
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _googlePlayValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("Application ID") };
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _amazonAppstoreValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("Application ID") };
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _levelPlayValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("iOS App Key"), new YoFaGameServicesChannelValueConfiguration("Android App Key") };
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _steamValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("App ID") };
        [SerializeField] private List<YoFaGameServicesChannelValueConfiguration> _customValues = new List<YoFaGameServicesChannelValueConfiguration> { new YoFaGameServicesChannelValueConfiguration("Channel ID") };

        public YoFaGameServicesConfigurationChannel SelectedChannel => _selectedChannel;
        public string UnityCloudProjectId => _unityCloudProjectId ?? string.Empty;

        internal void SetNativeLevelPlayKeys(string iosAppKey, string androidAppKey)
        {
            SetLevelPlayValue("iOS App Key", iosAppKey);
            SetLevelPlayValue("Android App Key", androidAppKey);
        }

        private void SetLevelPlayValue(string key, string value)
        {
            for (int index = 0; index < _levelPlayValues.Count; index++)
            {
                if (_levelPlayValues[index].Key != key) continue;
                _levelPlayValues[index] = new YoFaGameServicesChannelValueConfiguration(key, value);
                return;
            }
            _levelPlayValues.Add(new YoFaGameServicesChannelValueConfiguration(key, value));
        }

        public IReadOnlyList<YoFaGameServicesChannelValueConfiguration> GetValues(YoFaGameServicesConfigurationChannel channel)
        {
            switch (channel)
            {
                case YoFaGameServicesConfigurationChannel.AppleAppStore: return GetConfiguredValues(_appleAppStoreValues);
                case YoFaGameServicesConfigurationChannel.GooglePlay: return GetConfiguredValues(_googlePlayValues);
                case YoFaGameServicesConfigurationChannel.AmazonAppstore: return GetConfiguredValues(_amazonAppstoreValues);
                case YoFaGameServicesConfigurationChannel.LevelPlay: return GetConfiguredValues(_levelPlayValues);
                case YoFaGameServicesConfigurationChannel.Steam: return GetConfiguredValues(_steamValues);
                case YoFaGameServicesConfigurationChannel.Custom: return GetConfiguredValues(_customValues);
                default: return Array.Empty<YoFaGameServicesChannelValueConfiguration>();
            }
        }

        public string GetValue(YoFaGameServicesConfigurationChannel channel, string key)
        {
            foreach (YoFaGameServicesChannelValueConfiguration value in GetValues(channel))
            {
                if (string.Equals(value.Key, key, StringComparison.OrdinalIgnoreCase)) return value.Value;
            }

            return string.Empty;
        }

        private static IReadOnlyList<YoFaGameServicesChannelValueConfiguration> GetConfiguredValues(List<YoFaGameServicesChannelValueConfiguration> values)
        {
            return values == null ? Array.Empty<YoFaGameServicesChannelValueConfiguration>() : values;
        }
    }

    /// <summary>Primitive provider names keep the shared SO compilable when an optional feature assembly is absent.</summary>
    [Serializable]
    public sealed class YoFaGameServicesPlatformConfiguration
    {
        [SerializeField] private ServicePlatform _platform;
        [SerializeField] private string _inAppPurchaseProvider = string.Empty;
        [SerializeField] private string _adsProvider = string.Empty;
        [SerializeField] private string _adsAppKey = string.Empty;
        [SerializeField] private string _cloudSaveProvider = string.Empty;
        [SerializeField] private string _cloudSaveEnvironment = string.Empty;
        [SerializeField] private string _crashReportingProvider = string.Empty;
        [SerializeField] private string _authenticationProvider = string.Empty;
        [SerializeField] private string _authenticationClientId = string.Empty;
        [SerializeField] private string _remoteConfigProvider = string.Empty;
        [SerializeField] private string _remoteConfigEnvironmentId = string.Empty;

        public YoFaGameServicesPlatformConfiguration()
        {
        }

        public YoFaGameServicesPlatformConfiguration(ServicePlatform platform)
        {
            _platform = platform;
            bool editor = platform == ServicePlatform.Editor;
            bool mobile = platform == ServicePlatform.IOSAppStore || platform == ServicePlatform.AndroidGooglePlay
                || platform == ServicePlatform.AndroidAmazon || platform == ServicePlatform.AndroidOther;
            bool store = platform == ServicePlatform.IOSAppStore || platform == ServicePlatform.AndroidGooglePlay;
            string localProvider = editor ? "Fake" : "None";
            _inAppPurchaseProvider = store ? "UnityInAppPurchase" : localProvider;
            _adsProvider = mobile ? "LevelPlay" : localProvider;
            _cloudSaveProvider = mobile ? "UnityCloudSave" : localProvider;
            _crashReportingProvider = mobile ? "UnityDiagnostics" : localProvider;
            _authenticationProvider = mobile || editor ? "UnityAuthentication" : "None";
            _remoteConfigProvider = mobile ? "UnityRemoteConfig" : localProvider;
        }

        public YoFaGameServicesPlatformConfiguration(ServicePlatform platform, string inAppPurchaseProvider, string adsProvider, string adsAppKey, string cloudSaveProvider, string cloudSaveEnvironment, string crashReportingProvider, string authenticationProvider, string authenticationClientId, string remoteConfigProvider, string remoteConfigEnvironmentId)
        {
            _platform = platform;
            _inAppPurchaseProvider = inAppPurchaseProvider;
            _adsProvider = adsProvider;
            _adsAppKey = adsAppKey;
            _cloudSaveProvider = cloudSaveProvider;
            _cloudSaveEnvironment = cloudSaveEnvironment;
            _crashReportingProvider = crashReportingProvider;
            _authenticationProvider = authenticationProvider;
            _authenticationClientId = authenticationClientId;
            _remoteConfigProvider = remoteConfigProvider;
            _remoteConfigEnvironmentId = remoteConfigEnvironmentId;
        }

        public ServicePlatform Platform => _platform;
        public string InAppPurchaseProvider => _inAppPurchaseProvider ?? string.Empty;
        public string AdsProvider => _adsProvider ?? string.Empty;
        public string AdsAppKey => _adsAppKey ?? string.Empty;
        public string CloudSaveProvider => _cloudSaveProvider ?? string.Empty;
        public string CloudSaveEnvironment => _cloudSaveEnvironment ?? string.Empty;
        public string CrashReportingProvider => _crashReportingProvider ?? string.Empty;
        public string AuthenticationProvider => _authenticationProvider ?? string.Empty;
        public string AuthenticationClientId => _authenticationClientId ?? string.Empty;
        public string RemoteConfigProvider => _remoteConfigProvider ?? string.Empty;
        public string RemoteConfigEnvironmentId => _remoteConfigEnvironmentId ?? string.Empty;

        internal void SetNativeEnvironment(string environmentName, string remoteConfigEnvironmentId)
        {
            _cloudSaveEnvironment = environmentName;
            _remoteConfigEnvironmentId = remoteConfigEnvironmentId;
        }

        public string GetProviderName(GameServiceModule module)
        {
            switch (module)
            {
                case GameServiceModule.Analytics: return string.Empty;
                case GameServiceModule.IAP: return InAppPurchaseProvider;
                case GameServiceModule.Ads: return AdsProvider;
                case GameServiceModule.CloudSave: return CloudSaveProvider;
                case GameServiceModule.CrashReporting: return CrashReportingProvider;
                case GameServiceModule.Authentication: return AuthenticationProvider;
                case GameServiceModule.RemoteConfig: return RemoteConfigProvider;
                default: return string.Empty;
            }
        }
    }

    [Serializable]
    public sealed class YoFaGameServicesInAppPurchaseProductConfiguration
    {
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private string _description = string.Empty;
        [SerializeField] private string _productId = string.Empty;
        [SerializeField] private string _appleProductId = string.Empty;
        [SerializeField] private string _googlePlayProductId = string.Empty;
        [SerializeField] private int _quantity;
        [SerializeField] private string _price = string.Empty;
        [SerializeField] private YoFaGameServicesCurrency _currency = YoFaGameServicesCurrency.USD;
        [SerializeField] private YoFaGameServicesInAppPurchaseProductKind _kind = YoFaGameServicesInAppPurchaseProductKind.Consumable;

        public YoFaGameServicesInAppPurchaseProductConfiguration()
        {
        }

        public YoFaGameServicesInAppPurchaseProductConfiguration(string displayName, string description, string productId, int quantity, string price, YoFaGameServicesCurrency currency, YoFaGameServicesInAppPurchaseProductKind kind)
        {
            _displayName = displayName;
            _description = description;
            _productId = productId;
            _appleProductId = productId;
            _googlePlayProductId = productId;
            _quantity = quantity;
            _price = price;
            _currency = currency;
            _kind = kind;
        }

        public string Name => _displayName ?? string.Empty;
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? ProductId : Name;
        public string Description => _description ?? string.Empty;
        public string ProductId => _productId ?? string.Empty;
        public string AppleProductId => _appleProductId ?? string.Empty;
        public string GooglePlayProductId => _googlePlayProductId ?? string.Empty;
        public string EconomyPurchaseId => YoFaGameServicesProductId.ToEconomyResourceId(ProductId);
        public int Quantity => _quantity;
        public string Price => _price ?? string.Empty;
        public string Currency => _currency.ToString();
        public YoFaGameServicesInAppPurchaseProductKind Kind => _kind;

        internal void SetNativeStoreIds(string appleProductId, string googlePlayProductId)
        {
            _appleProductId = appleProductId;
            _googlePlayProductId = googlePlayProductId;
        }

        public bool TryGetPrice(out decimal price)
        {
            return decimal.TryParse(Price, NumberStyles.Number, CultureInfo.InvariantCulture, out price);
        }
    }

    [Serializable]
    public sealed class YoFaGameServicesAdsPlacementConfiguration
    {
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private YoFaGameServicesAdPlacementPurpose _purpose = YoFaGameServicesAdPlacementPurpose.RewardedCoins;
        [SerializeField] private string _placementId = string.Empty;
        [SerializeField] private string _applePlacementId = string.Empty;
        [SerializeField] private string _googlePlayPlacementId = string.Empty;
        [SerializeField] private string _steamPlacementId = string.Empty;
        [SerializeField] private string _rewardItemId = string.Empty;
        [SerializeField] private int _rewardQuantity;
        [SerializeField] private YoFaGameServicesAdFormat _format = YoFaGameServicesAdFormat.Rewarded;

        public YoFaGameServicesAdsPlacementConfiguration()
        {
        }

        public YoFaGameServicesAdsPlacementConfiguration(string displayName, YoFaGameServicesAdPlacementPurpose purpose, string placementId, string rewardItemId, int rewardQuantity, YoFaGameServicesAdFormat format)
        {
            _displayName = displayName;
            _purpose = purpose;
            _placementId = placementId;
            _applePlacementId = string.Empty;
            _googlePlayPlacementId = string.Empty;
            _steamPlacementId = string.Empty;
            _rewardItemId = rewardItemId;
            _rewardQuantity = rewardQuantity;
            _format = format;
        }

        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? PlacementId : _displayName;
        public YoFaGameServicesAdPlacementPurpose Purpose => _purpose;
        public string PlacementId => _placementId ?? string.Empty;
        public string ApplePlacementId => _applePlacementId ?? string.Empty;
        public string GooglePlayPlacementId => _googlePlayPlacementId ?? string.Empty;
        public string SteamPlacementId => _steamPlacementId ?? string.Empty;
        public string RewardItemId => _rewardItemId ?? string.Empty;
        public int RewardQuantity => _rewardQuantity;
        public YoFaGameServicesAdFormat Format => _format;

        internal void SetNativeUnits(string appleUnitId, string googlePlayUnitId)
        {
            _applePlacementId = appleUnitId;
            _googlePlayPlacementId = googlePlayUnitId;
        }
    }

    [Serializable]
    public sealed class YoFaGameServicesCloudSaveTestConfiguration
    {
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private string _slotId = string.Empty;
        [SerializeField] private string _payload = string.Empty;

        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? SlotId : _displayName;
        public string SlotId => _slotId ?? string.Empty;
        public string Payload => _payload ?? string.Empty;
    }

    [Serializable]
    public sealed class YoFaGameServicesRemoteConfigTestConfiguration
    {
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private string _key = string.Empty;
        [SerializeField] private string _defaultValue = string.Empty;
        [SerializeField] private string _expectedOverrideValue = string.Empty;
        [SerializeField] private string _userAttributeKey = string.Empty;
        [SerializeField] private string _appAttributeKey = string.Empty;

        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? Key : _displayName;
        public string Key => _key ?? string.Empty;
        public string DefaultValue => _defaultValue ?? string.Empty;
        public string ExpectedOverrideValue => _expectedOverrideValue ?? string.Empty;
        public string UserAttributeKey => _userAttributeKey ?? string.Empty;
        public string AppAttributeKey => _appAttributeKey ?? string.Empty;
    }
}
