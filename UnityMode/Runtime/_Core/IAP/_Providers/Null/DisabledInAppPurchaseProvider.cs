using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP.Providers.Null
{
    public sealed class DisabledInAppPurchaseProvider : InAppPurchaseServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products)
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("In-app purchase is disabled for this platform."));
        }

        protected override Task<InAppPurchaseResult> PurchaseProductAsync(InAppPurchaseProduct product)
        {
            return Task.FromResult(InAppPurchaseResult.Failure(product.Id, ServiceError.Disabled, "In-app purchase is disabled for this platform."));
        }

        public override Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase)
        {
            return Task.FromResult(ServiceResult.Failure(ServiceError.Disabled, "In-app purchase is disabled for this platform."));
        }
    }

    public sealed class DisabledInAppPurchaseProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            InAppPurchaseServices.RegisterProvider(InAppPurchaseProviderType.None, () => new DisabledInAppPurchaseProvider());
        }
    }
}
