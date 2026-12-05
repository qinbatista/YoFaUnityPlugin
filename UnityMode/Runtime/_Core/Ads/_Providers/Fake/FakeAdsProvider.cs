using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads.Providers.Fake
{
    public sealed class FakeAdsProvider : AdsServiceBase
    {
        public override AdsCapabilities Capabilities { get; } = new AdsCapabilities(true, true, false, false);

        protected override Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            return Task.FromResult(AdShowResult.Shown(placement.CanonicalId));
        }
    }

    public sealed class FakeAdsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AdsServices.RegisterProvider(AdsProviderType.Fake, () => new FakeAdsProvider());
        }
    }
}
