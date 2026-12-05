using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP.Providers.Fake
{
    /// <summary>Deterministic Editor-only purchase flow. It never contacts Apple or Google Play.</summary>
    public sealed class EditorInAppPurchaseProvider : InAppPurchaseServiceBase
    {
        public override async Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products)
        {
            ServiceResult result = await base.InitializeAsync(products);
            if (result.Succeeded) SetCurrentUserId(YoFaGamesUserId.Value);
            return result;
        }

        protected override Task<InAppPurchaseResult> PurchaseProductAsync(InAppPurchaseProduct product)
        {
            return Task.FromResult(InAppPurchaseResult.Pending(product.Id, product.GooglePlayProductId, "fake:" + product.Id, "fake-" + product.Id, CurrentUserId));
        }

        public override Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase)
        {
            if (purchase == null || !purchase.Succeeded || !purchase.RequiresConfirmation) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "A pending Editor purchase is required."));
            return Task.FromResult(ServiceResult.Success());
        }
    }

    public sealed class EditorInAppPurchaseProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            InAppPurchaseServices.RegisterProvider(InAppPurchaseProviderType.Fake, () => new EditorInAppPurchaseProvider());
        }
    }
}
