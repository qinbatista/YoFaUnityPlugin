using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public sealed class YoFaGameServicesAdsContributor : IYoFaGameServicesModuleContributor, IYoFaGameServicesSessionParticipant
    {
        public GameServiceModule Module => GameServiceModule.Ads;
        public bool SupportsInitialization => true;
        public int ShutdownOrder => 40;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return AdsProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, AdsProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.Ads, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            return YoFaGameServicesConfigurationCore.TryGetProviderSelection(providers, CreateSettings(providers), platform, AdsProviderBuildDefinitions.Get, out selection);
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            if (!TryGetBuildSelection(platform, out selection)) return ServiceResult.Failure(ServiceError.Configuration, "Ads has an unknown or missing provider for " + platform + ".");
            if (selection.Definition.ProviderName == AdsProviderType.None.ToString()) return ServiceResult.Success();
            foreach (AdsCatalogCore.PlacementId placement in CreatePlacements())
            {
                ServiceResult formatResult = ValidateOneShotPlacement(placement.Id);
                if (!formatResult.Succeeded) return formatResult;
            }
            if (selection.Definition.ProviderName == AdsProviderType.UnityAds.ToString())
            {
                ServiceResult settingsResult = selection.Settings.ValidateRequired("gameId");
                if (!settingsResult.Succeeded) return settingsResult;
            }

            if (selection.Definition.ProviderName == AdsProviderType.LevelPlay.ToString())
            {
                ServiceResult settingsResult = selection.Settings.ValidateRequired("appKey");
                if (!settingsResult.Succeeded) return settingsResult;
            }

            foreach (KeyValuePair<string, IReadOnlyDictionary<ServicePlatform, string>> placement in CreatePlacementIds())
            {
                string storePlacementId;
                if (!placement.Value.TryGetValue(platform, out storePlacementId) || string.IsNullOrWhiteSpace(storePlacementId) || storePlacementId == "UPDATE_ME") return ServiceResult.Failure(ServiceError.Configuration, "Placement " + placement.Key + " needs an ID for " + platform + ".");
            }

            return ServiceResult.Success();
        }

        public async Task<ServiceResult> InitializeAsync()
        {
            return await YoFaGamesAdsController.Instance.InitializeProvider();
        }

        public async Task ShutdownAsync()
        {
            await YoFaGamesAdsController.Instance.ShutdownProvider();
        }

        internal static Task<ServiceResult> InitializeProvider()
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            if (AdsServices.Default.Status == ServiceStatus.Ready) return Task.FromResult(ServiceResult.Success());
            IReadOnlyDictionary<ServicePlatform, AdsProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.Ads, out providers, out error)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, error));
            return AdsServices.InitializeAsync(providers, CreateSettings(providers), CreatePlacementIds(), CreatePlacementFormats(), CancellationToken.None);
        }

        internal static ServiceResult ValidateOneShotPlacement(string placementId)
        {
            foreach (YoFaGameServicesAdsPlacementConfiguration placement in YoFaGameServicesProjectConfiguration.LoadRequired().AdsPlacements)
            {
                if (!string.Equals(placement.PlacementId, placementId, StringComparison.Ordinal)) continue;
                if (placement.Format == YoFaGameServicesAdFormat.Banner || placement.Format == YoFaGameServicesAdFormat.MediumRectangle) return ServiceResult.Failure(ServiceError.UnsupportedPlatform, "One-shot Ads Show does not support persistent Banner or MREC ads.");
                return ServiceResult.Success();
            }
            return ServiceResult.Failure(ServiceError.Configuration, "The project configuration has no Ads placement for '" + placementId + "'.");
        }

        internal static IReadOnlyList<AdsCatalogCore.PlacementId> CreatePlacements()
        {
            List<AdsCatalogCore.PlacementId> placements = new List<AdsCatalogCore.PlacementId>();
            foreach (YoFaGameServicesAdsPlacementConfiguration placement in YoFaGameServicesProjectConfiguration.LoadRequired().AdsPlacements)
            {
                AdFormat format = (AdFormat)placement.Format;
                placements.Add(new AdsCatalogCore.PlacementId(placement.PlacementId, new AdsCatalogCore.ChannelPlacement(placement.ApplePlacementId, placement.RewardItemId, placement.RewardQuantity, format), new AdsCatalogCore.ChannelPlacement(placement.GooglePlayPlacementId, placement.RewardItemId, placement.RewardQuantity, format), new AdsCatalogCore.ChannelPlacement(placement.SteamPlacementId, placement.RewardItemId, placement.RewardQuantity, format)));
            }

            return placements.AsReadOnly();
        }

        internal static AdsCatalogCore.PlacementId GetPlacement(YoFaGameServicesAdPlacementPurpose purpose)
        {
            IReadOnlyList<YoFaGameServicesAdsPlacementConfiguration> configuredPlacements = YoFaGameServicesProjectConfiguration.LoadRequired().AdsPlacements;
            IReadOnlyList<AdsCatalogCore.PlacementId> placements = CreatePlacements();
            for (int index = 0; index < configuredPlacements.Count; index++)
            {
                if (configuredPlacements[index].Purpose == purpose) return placements[index];
            }

            throw new InvalidOperationException("The project configuration has no Ads placement for " + purpose + ".");
        }

        private static IReadOnlyDictionary<ProviderTarget<AdsProviderType>, ProviderSettings> CreateSettings(IReadOnlyDictionary<ServicePlatform, AdsProviderType> providers)
        {
            Dictionary<ProviderTarget<AdsProviderType>, ProviderSettings> settings = new Dictionary<ProviderTarget<AdsProviderType>, ProviderSettings>();
            YoFaGameServicesProjectConfiguration configuration = YoFaGameServicesProjectConfiguration.LoadRequired();
            foreach (YoFaGameServicesPlatformConfiguration platform in configuration.Platforms)
            {
                AdsProviderType providerType;
                if (!providers.TryGetValue(platform.Platform, out providerType)) continue;
                string appKey = platform.AdsAppKey;
                if (providerType == AdsProviderType.LevelPlay)
                {
                    string commonKey;
                    switch (platform.Platform)
                    {
                        case ServicePlatform.IOSAppStore: commonKey = "iOS App Key"; break;
                        case ServicePlatform.AndroidGooglePlay:
                        case ServicePlatform.AndroidAmazon:
                        case ServicePlatform.AndroidOther: commonKey = "Android App Key"; break;
                        default: continue;
                    }

                    appKey = configuration.ChannelConfiguration?.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, commonKey) ?? string.Empty;
                }

                if (string.IsNullOrWhiteSpace(appKey)) continue;
                if (providerType == AdsProviderType.LevelPlay)
                {
                    settings[new ProviderTarget<AdsProviderType>(platform.Platform, providerType)] = ProviderSettings.From(new KeyValuePair<string, string>("appKey", appKey), new KeyValuePair<string, string>("coppa", configuration.ChannelConfiguration.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, "COPPA Child Directed")), new KeyValuePair<string, string>("gdprConsent", configuration.ChannelConfiguration.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, "GDPR Consent")), new KeyValuePair<string, string>("doNotSell", configuration.ChannelConfiguration.GetValue(YoFaGameServicesConfigurationChannel.LevelPlay, "CCPA Do Not Sell")));
                    continue;
                }
                string key = providerType == AdsProviderType.UnityAds ? "gameId" : "appKey";
                settings[new ProviderTarget<AdsProviderType>(platform.Platform, providerType)] = providerType == AdsProviderType.UnityAds
                    ? ProviderSettings.From(new KeyValuePair<string, string>(key, appKey),
                        new KeyValuePair<string, string>("testMode", configuration.EnvironmentMode == YoFaGameServicesEnvironmentMode.Debug ? "true" : "false"))
                    : ProviderSettings.From(new KeyValuePair<string, string>(key, appKey));
            }

            return settings;
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, string>> CreatePlacementIds()
        {
            Dictionary<string, IReadOnlyDictionary<ServicePlatform, string>> placementIds = new Dictionary<string, IReadOnlyDictionary<ServicePlatform, string>>();
            foreach (AdsCatalogCore.PlacementId placement in CreatePlacements())
            {
                placementIds[placement.Id] = new Dictionary<ServicePlatform, string>
                {
                    [ServicePlatform.Editor] = placement.Id,
                    [ServicePlatform.IOSAppStore] = placement.Apple.StorePlacementId,
                    [ServicePlatform.AndroidGooglePlay] = placement.GooglePlay.StorePlacementId,
                    [ServicePlatform.AndroidAmazon] = placement.GooglePlay.StorePlacementId,
                    [ServicePlatform.AndroidOther] = placement.GooglePlay.StorePlacementId,
                    [ServicePlatform.WindowsSteam] = placement.Steam.StorePlacementId,
                    [ServicePlatform.MacSteam] = placement.Steam.StorePlacementId,
                    [ServicePlatform.LinuxSteam] = placement.Steam.StorePlacementId
                };
            }

            return placementIds;
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>> CreatePlacementFormats()
        {
            Dictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>> placementFormats = new Dictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>>();
            foreach (AdsCatalogCore.PlacementId placement in CreatePlacements())
            {
                placementFormats[placement.Id] = new Dictionary<ServicePlatform, AdFormat>
                {
                    [ServicePlatform.Editor] = placement.GooglePlay.Format,
                    [ServicePlatform.IOSAppStore] = placement.Apple.Format,
                    [ServicePlatform.AndroidGooglePlay] = placement.GooglePlay.Format,
                    [ServicePlatform.AndroidAmazon] = placement.GooglePlay.Format,
                    [ServicePlatform.AndroidOther] = placement.GooglePlay.Format,
                    [ServicePlatform.WindowsSteam] = placement.Steam.Format,
                    [ServicePlatform.MacSteam] = placement.Steam.Format,
                    [ServicePlatform.LinuxSteam] = placement.Steam.Format
                };
            }

            return placementFormats;
        }
    }
}
