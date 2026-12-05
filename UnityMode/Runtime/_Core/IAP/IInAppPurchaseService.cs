using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public enum InAppPurchaseInitializationPurpose { FreshMetadata, Purchase }

    /// <summary>Optional provider capability; legacy initialization always requests fresh metadata.</summary>
    public interface IInAppPurchasePurposeInitialization
    {
        Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products, InAppPurchaseInitializationPurpose purpose);
    }

    /// <summary>Optional capability for comparing the displayed offer immediately before starting a new native order.</summary>
    public interface IInAppPurchaseQuotedCheckout
    {
        Task<InAppPurchaseResult> PurchaseDisplayedProductAsync(InAppPurchaseStoreProduct displayedProduct, string expectedUserId, CancellationToken checkoutCancellation);
    }

    /// <summary>Private provider contract behind the game-facing YoFaGamesIAPController.</summary>
    public interface IInAppPurchaseService
    {
        ServiceStatus Status { get; }
        string CurrentUserId { get; }
        Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products);
        Task<InAppPurchaseResult> PurchaseAsync(string productId);
        Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase);
        Task<InAppPurchaseStoreStateResult> FetchStoreStateAsync();
        Task ShutdownAsync();
    }
}
