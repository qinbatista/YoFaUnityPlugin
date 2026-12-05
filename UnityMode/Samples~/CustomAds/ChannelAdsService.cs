using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.Ads;

namespace YoFaUnityPlugin.Samples
{
    public sealed class ChannelAdsService : AdsServiceBase, IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AdsServices.RegisterProvider(AdsProviderType.Custom, () => new ChannelAdsService());
        }

        protected override Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            // Replace this preview with the channel SDK's completion callback.
            return Task.FromResult(AdShowResult.Skipped(placement.CanonicalId));
        }
    }
}
