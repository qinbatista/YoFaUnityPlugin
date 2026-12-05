using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads.Providers.Null
{
    public sealed class NullAdsProvider : AdsServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("Ads are explicitly disabled."));
        }

        protected override Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            return Task.FromResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Disabled, "Ads are disabled."));
        }
    }

    public sealed class NullAdsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AdsServices.RegisterProvider(AdsProviderType.None, () => new NullAdsProvider());
        }
    }
}
