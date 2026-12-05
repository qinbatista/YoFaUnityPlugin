namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public sealed class AdsCapabilities
    {
        public bool SupportsRewardedAds { get; }
        public bool SupportsInterstitialAds { get; }
        public bool SupportsBannerAds { get; }
        public bool SupportsMediumRectangleAds { get; }

        public AdsCapabilities(bool supportsRewardedAds, bool supportsInterstitialAds, bool supportsBannerAds, bool supportsMediumRectangleAds = false)
        {
            SupportsRewardedAds = supportsRewardedAds;
            SupportsInterstitialAds = supportsInterstitialAds;
            SupportsBannerAds = supportsBannerAds;
            SupportsMediumRectangleAds = supportsMediumRectangleAds;
        }
    }
}
