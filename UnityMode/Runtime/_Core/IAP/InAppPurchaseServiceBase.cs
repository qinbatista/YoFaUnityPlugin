using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    /// <summary>Shared provider setup. Store SDK work remains in the selected provider.</summary>
    public abstract class InAppPurchaseServiceBase : IInAppPurchaseService, IInAppPurchasePurposeInitialization
    {
        private readonly Dictionary<string, InAppPurchaseProduct> _products = new Dictionary<string, InAppPurchaseProduct>(StringComparer.Ordinal);

        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;
        public string CurrentUserId { get; private set; } = "";

        public virtual Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products, InAppPurchaseInitializationPurpose purpose)
        {
            return InitializeAsync(products);
        }

        public virtual Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products)
        {
            if (products == null) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "At least one in-app purchase product is required."));

            _products.Clear();
            int productCount = 0;
            foreach (InAppPurchaseProduct product in products)
            {
                productCount++;
                if (product == null || string.IsNullOrWhiteSpace(product.Id)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Every in-app purchase product needs an ID."));
                if (!InAppPurchaseProduct.IsCanonicalProductId(product.Id)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, InAppPurchaseProduct.GetProductIdValidationMessage(product.Id)));
                if (!InAppPurchaseProduct.IsCanonicalProductId(product.AppleProductId) || !InAppPurchaseProduct.IsCanonicalProductId(product.GooglePlayProductId)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Apple and Google product IDs must each use lowercase reverse-domain format. " + InAppPurchaseProduct.GetProductIdValidationMessage(product.Id)));
                if (!product.HasUnityEconomyPurchaseId) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, YoFaGameServicesProductId.GetEconomyValidationMessage(product.EconomyPurchaseId)));
                if (_products.ContainsKey(product.Id)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Duplicate in-app purchase product ID: " + product.Id + "."));
                _products.Add(product.Id, product);
            }

            if (productCount == 0) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "At least one in-app purchase product is required."));

            Status = ServiceStatus.Ready;
            return Task.FromResult(ServiceResult.Success());
        }

        public async Task<InAppPurchaseResult> PurchaseAsync(string productId)
        {
            if (Status == ServiceStatus.Disabled) return InAppPurchaseResult.Failure(productId, ServiceError.Disabled, "In-app purchase is disabled for this platform.");
            if (Status != ServiceStatus.Ready) return InAppPurchaseResult.Failure(productId, ServiceError.NotInitialized, "In-app purchase is not initialized.");

            InAppPurchaseProduct product;
            if (!TryGetProduct(productId, out product)) return InAppPurchaseResult.Failure(productId, ServiceError.Configuration, "Unknown in-app purchase product: " + productId + ".");
            return await PurchaseProductAsync(product);
        }

        public virtual Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase)
        {
            return Task.FromResult(ServiceResult.Failure(ServiceError.UnsupportedPlatform, "The selected provider does not require purchase confirmation."));
        }

        public virtual Task<InAppPurchaseStoreStateResult> FetchStoreStateAsync()
        {
            return Task.FromResult(InAppPurchaseStoreStateResult.Failure(ServiceError.UnsupportedPlatform, "The selected provider cannot read an authoritative store wallet.", CurrentUserId));
        }

        public virtual Task ShutdownAsync()
        {
            _products.Clear();
            CurrentUserId = "";
            Status = ServiceStatus.Uninitialized;
            return Task.CompletedTask;
        }

        protected bool TryGetProduct(string productId, out InAppPurchaseProduct product)
        {
            return _products.TryGetValue(productId, out product);
        }

        protected void SetCurrentUserId(string userId)
        {
            CurrentUserId = userId ?? "";
        }

        protected abstract Task<InAppPurchaseResult> PurchaseProductAsync(InAppPurchaseProduct product);
    }
}
