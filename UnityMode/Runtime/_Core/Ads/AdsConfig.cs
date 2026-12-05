using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public sealed class AdsConfig
    {
        public ServicePlatform Platform { get; }
        public AdsProviderType ProviderType { get; }
        public ProviderSettings ProviderSettings { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, string>> PlacementIds { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>> PlacementFormats { get; }
        public int InitializationTimeoutMilliseconds { get; }
        public int ShowTimeoutMilliseconds { get; }

        public AdsConfig(ServicePlatform platform, AdsProviderType providerType, ProviderSettings providerSettings, IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, string>> placementIds, IReadOnlyDictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>> placementFormats, int initializationTimeoutMilliseconds = 30000, int showTimeoutMilliseconds = 120000)
        {
            Platform = platform;
            ProviderType = providerType;
            ProviderSettings = providerSettings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
            PlacementIds = placementIds ?? new Dictionary<string, IReadOnlyDictionary<ServicePlatform, string>>();
            PlacementFormats = placementFormats ?? new Dictionary<string, IReadOnlyDictionary<ServicePlatform, AdFormat>>();
            InitializationTimeoutMilliseconds = initializationTimeoutMilliseconds;
            ShowTimeoutMilliseconds = showTimeoutMilliseconds;
        }

        public bool TryResolvePlacement(string canonicalPlacementId, out AdPlacement placement)
        {
            IReadOnlyDictionary<ServicePlatform, string> platformIds;
            string providerPlacementId;
            if (!PlacementIds.TryGetValue(canonicalPlacementId, out platformIds) || !platformIds.TryGetValue(Platform, out providerPlacementId) || string.IsNullOrWhiteSpace(providerPlacementId) || providerPlacementId == "UPDATE_ME")
            {
                placement = null;
                return false;
            }

            IReadOnlyDictionary<ServicePlatform, AdFormat> platformFormats;
            AdFormat format;
            if (!PlacementFormats.TryGetValue(canonicalPlacementId, out platformFormats) || !platformFormats.TryGetValue(Platform, out format)) format = AdFormat.Interstitial;
            placement = new AdPlacement(canonicalPlacementId, providerPlacementId, format);
            return true;
        }
    }
}
