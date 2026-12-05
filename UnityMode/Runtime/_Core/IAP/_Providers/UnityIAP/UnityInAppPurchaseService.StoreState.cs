#if GAME_SERVICES_UNITY_IN_APP_PURCHASE && HAS_UNITY_IN_APP_PURCHASING_5_4 && HAS_UNITY_ECONOMY_3_5 && HAS_UNITY_AUTHENTICATION && (UNITY_IOS || UNITY_ANDROID)
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Analytics;
using Unity.Services.Economy;
using Unity.Services.Economy.Model;
using UnityEngine;
using UnityEngine.Purchasing;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.IAP;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.IAP.Providers.UnityIAP
{
    public sealed partial class UnityInAppPurchaseService
    {
        public override async Task<InAppPurchaseStoreStateResult> FetchStoreStateAsync()
        {
            if (Status != ServiceStatus.Ready)
            {
                if (_walletSession == null) return InAppPurchaseStoreStateResult.Failure(ServiceError.NotInitialized, "Unity IAP is not initialized.", CurrentUserId);
                return await ReadWalletOnlyAsync(_storeInitializationResult);
            }

            List<InAppPurchaseResult> recoveredPurchases = new List<InAppPurchaseResult>();
            try
            {
                ServiceResult purchasingReadiness = _walletSession == null ? ServiceResult.Success() : await _walletSession.CheckReadinessAsync();
                // Transaction identity retains multiple unfinished consumable orders for the same SKU.
                List<PendingOrder> pendingOrders = new List<PendingOrder>(_unfulfilledOrders.Values);
                foreach (PendingOrder order in pendingOrders)
                {
                    string productId = GetProductId(order);
                    InAppPurchaseProduct product;
                    if (!TryGetProduct(productId, out product)) return InAppPurchaseStoreStateResult.Failure(ServiceError.Configuration, "An unfinished store product is missing from the configured catalog.", CurrentUserId, recoveredPurchases.AsReadOnly());
                    if (!purchasingReadiness.Succeeded)
                    {
                        recoveredPurchases.Add(InAppPurchaseResult.Pending(product.Id, GetStoreProductId(product), order.Info.Receipt,
                            order.Info.TransactionID, CurrentUserId).WithFailure(ServiceError.Pending, purchasingReadiness.Message));
                        continue;
                    }
                    _pendingOrders[productId] = order;
                    InAppPurchaseResult purchase = (await PurchaseProductAsync(product)).WithUserId(CurrentUserId);
                    if (purchase.Succeeded && purchase.RequiresConfirmation)
                    {
                        ServiceResult confirmation = await ConfirmPurchaseAsync(purchase);
                        purchase = confirmation.Succeeded ? purchase.Complete() : purchase.WithFailure(confirmation.Error, confirmation.Message);
                    }
                    recoveredPurchases.Add(purchase);
                    if (!purchase.Succeeded) return InAppPurchaseStoreStateResult.Failure(purchase.Error, purchase.Message, CurrentUserId, recoveredPurchases.AsReadOnly());
                }

                foreach (string productId in _deferredProducts)
                    recoveredPurchases.Add(InAppPurchaseResult.Failure(productId, ServiceError.Pending, "Unity IAP is awaiting store approval.").WithUserId(CurrentUserId));

                List<InAppPurchaseStoreProduct> products = new List<InAppPurchaseStoreProduct>(_unityProducts.Count);
                foreach (KeyValuePair<string, Product> entry in _unityProducts)
                {
                    Product product = entry.Value;
                    ProductMetadata metadata = product.metadata;
                    if (!TryGetProduct(entry.Key, out InAppPurchaseProduct configured) || product.definition.storeSpecificId != GetStoreProductId(configured) ||
                        metadata == null || string.IsNullOrWhiteSpace(metadata.isoCurrencyCode) || string.IsNullOrWhiteSpace(metadata.localizedPriceString) || metadata.localizedPrice < 0m)
                    {
                        ServiceResult metadataFailure = ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP returned incomplete localized product metadata.");
                        if (_walletSession == null) return InAppPurchaseStoreStateResult.Failure(metadataFailure.Error, metadataFailure.Message, CurrentUserId, recoveredPurchases.AsReadOnly());
                        FinishInitialization(metadataFailure);
                        return await ReadWalletOnlyAsync(metadataFailure, recoveredPurchases.AsReadOnly());
                    }
                    products.Add(new InAppPurchaseStoreProduct(entry.Key, product.definition.storeSpecificId, metadata.localizedPriceString, metadata.localizedPrice, metadata.isoCurrencyCode, product.availableToPurchase && purchasingReadiness.Succeeded));
                }

                List<InAppPurchaseCurrencyBalance> balances = new List<InAppPurchaseCurrencyBalance>();
                if (_walletSession != null)
                {
                    InAppPurchaseWalletSnapshot snapshot = await _walletSession.ReadBalancesAsync();
                    if (!snapshot.Result.Succeeded) return InAppPurchaseStoreStateResult.Failure(snapshot.Result.Error, snapshot.Result.Message, CurrentUserId, recoveredPurchases.AsReadOnly());
                    return InAppPurchaseStoreStateResult.Completed(CurrentUserId, products.AsReadOnly(), snapshot.Balances,
                        recoveredPurchases.AsReadOnly(), purchasingReadiness.Succeeded ? string.Empty : purchasingReadiness.Message, _hasCompletePurchaseInventory);
                }
                GetBalancesResult page = await EconomyService.Instance.PlayerBalances.GetBalancesAsync();
                while (page != null)
                {
                    if (page.Balances == null) return InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy returned no currency balance page.", CurrentUserId, recoveredPurchases.AsReadOnly());
                    foreach (PlayerBalance balance in page.Balances) balances.Add(new InAppPurchaseCurrencyBalance(balance.CurrencyId, balance.Balance));
                    if (!page.HasNext) break;
                    page = await page.GetNextAsync();
                    if (page == null) return InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy omitted a requested currency balance page.", CurrentUserId, recoveredPurchases.AsReadOnly());
                }
                if (page == null) return InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy returned no currency balances.", CurrentUserId, recoveredPurchases.AsReadOnly());
                return InAppPurchaseStoreStateResult.Completed(CurrentUserId, products.AsReadOnly(), balances.AsReadOnly(), recoveredPurchases.AsReadOnly(), hasCompletePurchaseInventory: _hasCompletePurchaseInventory);
            }
            catch (Exception exception)
            {
                return InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP store refresh failed: " + exception.Message, CurrentUserId, recoveredPurchases.AsReadOnly());
            }
        }

        private async Task<InAppPurchaseStoreStateResult> ReadWalletOnlyAsync(ServiceResult storeFailure, IReadOnlyList<InAppPurchaseResult> recoveredPurchases = null)
        {
            using (YoFaGamesUnityProviderSessionLease readLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync())
            {
                if (!readLease.IsAuthorized || readLease.UserId != CurrentUserId)
                    return InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "The authenticated wallet owner is unavailable or changed.", CurrentUserId, recoveredPurchases);
                InAppPurchaseWalletSnapshot snapshot = await _walletSession.ReadBalancesAsync();
                return snapshot.Result.Succeeded ? InAppPurchaseStoreStateResult.WalletOnly(CurrentUserId, snapshot.Balances,
                    storeFailure.Error, storeFailure.Message, recoveredPurchases) : InAppPurchaseStoreStateResult.Failure(snapshot.Result.Error, snapshot.Result.Message, CurrentUserId, recoveredPurchases);
            }
        }

    }
}
#endif
