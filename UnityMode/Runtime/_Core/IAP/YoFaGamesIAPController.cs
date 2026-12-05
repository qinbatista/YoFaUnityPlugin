using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.IAP;

namespace YoFaUnityPlugin
{
    /// <summary>One-shot game-facing IAP controller. Each purchase creates and releases its own provider lifecycle.</summary>
    public sealed class YoFaGamesIAPController
    {
        private static readonly object InstanceGate = new object();
        private static YoFaGamesIAPController _instance;

        private bool _isPurchasing;
        public bool IsOperationPending => _isPurchasing;
        public event Action<InAppPurchaseResult> PurchaseCompleted;
        public event Action<InAppPurchaseStoreStateResult> StoreStateCompleted;

        private YoFaGamesIAPController()
        {
        }

        public static YoFaGamesIAPController Instance
        {
            get
            {
                lock (InstanceGate)
                {
                    if (_instance == null) _instance = new YoFaGamesIAPController();
                    return _instance;
                }
            }
        }

        public static IReadOnlyList<InAppPurchaseProduct> Products => YoFaGameServicesIAPConfiguration.CreateProducts();
        public static string PrimaryCurrencyPackProductId => Products.Count == 0 ? string.Empty : Products[0].Id;

        /// <summary>Starts one Unity purchase; the Core event reports its final result and the controller releases every IAP resource.</summary>
        // code-gate: semantic-boundary=Public void trigger owns the one-shot async purchase lifecycle and final result publication.
        public void Purchase(YoFaGamesServicesProvider providerName, string productId)
        {
            RunPurchase(providerName, productId, null, null, CancellationToken.None);
        }

        /// <summary>Starts checkout only for the same player's still-current displayed offer. Cancellation applies until the native sheet opens.</summary>
        public void PurchaseDisplayedProduct(YoFaGamesServicesProvider providerName, InAppPurchaseStoreProduct displayedProduct, string expectedUserId, CancellationToken checkoutCancellation)
        {
            RunPurchase(providerName, displayedProduct?.ProductId, displayedProduct, expectedUserId, checkoutCancellation);
        }

        /// <summary>Recovers unfinished orders, then reads localized products and server currency balances.</summary>
        // code-gate: semantic-boundary=Public void trigger owns the one-shot store refresh lifecycle and final result publication.
        public void RefreshStore(YoFaGamesServicesProvider providerName)
        {
            RunStoreRefresh(providerName);
        }

        private async void RunStoreRefresh(YoFaGamesServicesProvider providerName)
        {
            if (_isPurchasing) return;

            _isPurchasing = true;
            InAppPurchaseStoreStateResult result = InAppPurchaseStoreStateResult.Failure(ServiceError.Unknown, "Store refresh did not start.");
            try
            {
                if (providerName != YoFaGamesServicesProvider.Unity) result = InAppPurchaseStoreStateResult.Failure(ServiceError.Configuration, "Supported IAP provider: Unity.");
                else
                {
                    ServiceResult initialization = await YoFaGameServicesIAPConfiguration.Initialize(Products);
                    bool canReadReceiverWallet = YoFaGameServicesIAPConfiguration.UsesReceiverWallet && !string.IsNullOrWhiteSpace(InAppPurchaseServices.Default.CurrentUserId);
                    result = initialization.Succeeded || canReadReceiverWallet ? await InAppPurchaseServices.Default.FetchStoreStateAsync() : InAppPurchaseStoreStateResult.Failure(initialization.Error, initialization.Message, InAppPurchaseServices.Default.CurrentUserId);
                }
            }
            catch (Exception exception)
            {
                result = InAppPurchaseStoreStateResult.Failure(ServiceError.ProviderUnavailable, "Store refresh failed: " + exception.Message, InAppPurchaseServices.Default.CurrentUserId);
            }
            finally
            {
                Action<InAppPurchaseStoreStateResult> listeners = StoreStateCompleted;
                StoreStateCompleted = null;
                try { await ReleaseAsync(); }
                catch (Exception exception) { Debug.LogException(exception); }
                try
                {
                    if (listeners != null)
                    {
                        foreach (Action<InAppPurchaseStoreStateResult> listener in listeners.GetInvocationList())
                        {
                            try { listener(result); }
                            catch (Exception exception) { Debug.LogException(exception); }
                        }
                    }
                }
                finally { StoreStateCompleted = null; }
            }
        }

        private async void RunPurchase(YoFaGamesServicesProvider providerName, string productId, InAppPurchaseStoreProduct displayedProduct, string expectedUserId, CancellationToken checkoutCancellation)
        {
            if (_isPurchasing) return;

            _isPurchasing = true;
#if YOFA_IAP_FAILURE_TEST && UNITY_ANDROID
            Debug.Log("[YOFA_IAP_FAILURE_TEST] state=begin cloud_project_linked=" + (!string.IsNullOrWhiteSpace(Application.cloudProjectId)).ToString().ToLowerInvariant());
            Debug.Log("[YOFA_IAP_FAILURE_TEST] state=purchase_requested");
#endif
            InAppPurchaseResult result = InAppPurchaseResult.Failure(productId, ServiceError.Unknown, "IAP purchase did not start.");
            try
            {
                IReadOnlyList<InAppPurchaseProduct> products = Products;
                if (providerName != YoFaGamesServicesProvider.Unity)
                {
                    result = InAppPurchaseResult.Failure(productId, ServiceError.Configuration, "Supported IAP provider: Unity.");
                }
                else if (string.IsNullOrWhiteSpace(productId))
                {
                    result = InAppPurchaseResult.Failure(string.Empty, ServiceError.Configuration, "A product ID is required.");
                }
                else if (products.Count == 0)
                {
                    result = InAppPurchaseResult.Failure(productId, ServiceError.Configuration, "The project configuration has no IAP products.");
                }
                else if (displayedProduct != null && (!displayedProduct.HasLocalizedPrice || !displayedProduct.AvailableToPurchase ||
                    string.IsNullOrWhiteSpace(displayedProduct.StoreProductId) || string.IsNullOrWhiteSpace(expectedUserId) || checkoutCancellation.IsCancellationRequested))
                {
                    result = InAppPurchaseResult.Failure(productId, ServiceError.Cancelled, "Refresh the displayed offer before buying.");
                }
                else
                {
                    InAppPurchaseInitializationPurpose purpose = displayedProduct == null ? InAppPurchaseInitializationPurpose.Purchase : InAppPurchaseInitializationPurpose.FreshMetadata;
                    ServiceResult initialization = await YoFaGameServicesIAPConfiguration.Initialize(products, purpose);
#if YOFA_IAP_FAILURE_TEST && UNITY_ANDROID
                    if (InAppPurchaseServices.CurrentProviderType == InAppPurchaseProviderType.UnityInAppPurchase) Debug.Log("[YOFA_IAP_FAILURE_TEST] state=provider_unity");
#endif
                    if (!initialization.Succeeded)
                    {
                        result = InAppPurchaseResult.Failure(productId, initialization.Error, initialization.Message, InAppPurchaseServices.Default.CurrentUserId);
                    }
                    else
                    {
                        IInAppPurchaseService service = InAppPurchaseServices.Default;
                        if (displayedProduct == null) result = await service.PurchaseAsync(productId);
                        else if (service is IInAppPurchaseQuotedCheckout checkout)
                            result = await checkout.PurchaseDisplayedProductAsync(displayedProduct, expectedUserId, checkoutCancellation);
                        else result = InAppPurchaseResult.Failure(productId, ServiceError.UnsupportedPlatform, "The selected provider cannot verify a displayed store price.");
                        result = result.WithUserId(service.CurrentUserId);
                        if (result.Succeeded && result.RequiresConfirmation)
                        {
                            ServiceResult confirmation = await ConfirmPurchase(result);
                            result = confirmation.Succeeded
                                ? result.Complete()
                                : result.WithFailure(confirmation.Error, confirmation.Message);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                result = InAppPurchaseResult.Failure(productId, ServiceError.Unknown, "IAP purchase failed: " + exception.Message, InAppPurchaseServices.Default.CurrentUserId);
            }

            finally
            {
                Action<InAppPurchaseResult> listeners = PurchaseCompleted;
                PurchaseCompleted = null;
                try
                {
                    await ReleaseAsync();
                }
                catch (Exception releaseException)
                {
                    Debug.LogException(releaseException);
                }

                PublishPurchaseCompleted(result, listeners);
#if YOFA_IAP_FAILURE_TEST && UNITY_ANDROID
                if (InAppPurchaseServices.CurrentProviderType == InAppPurchaseProviderType.None && !_isPurchasing && _instance == null && PurchaseCompleted == null)
                {
                    Debug.Log("[YOFA_IAP_FAILURE_TEST] state=provider_released");
                    Debug.Log("[YOFA_IAP_FAILURE_TEST] state=" + (result.Succeeded ? "failed" : "error_handled"));
                }
#endif
            }
        }

        private void PublishPurchaseCompleted(InAppPurchaseResult result, Action<InAppPurchaseResult> listeners)
        {
#if YOFA_IAP_FAILURE_TEST && UNITY_ANDROID
            Debug.Log("[YOFA_IAP_FAILURE_TEST] state=completion_received");
            if (!result.Succeeded) Debug.Log("[YOFA_IAP_FAILURE_TEST] state=purchase_failed error=" + result.Error);
#endif
            if (listeners == null) return;

            foreach (Action<InAppPurchaseResult> listener in listeners.GetInvocationList())
            {
                try
                {
                    listener(result);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private static async Task<ServiceResult> ConfirmPurchase(InAppPurchaseResult purchase)
        {
            if (purchase == null || !purchase.Succeeded || !purchase.RequiresConfirmation) return ServiceResult.Failure(ServiceError.Configuration, "A pending IAP purchase is required.");
            if (InAppPurchaseServices.CurrentProviderType == InAppPurchaseProviderType.None) return ServiceResult.Failure(ServiceError.NotInitialized, "IAP is not initialized.");
            return await InAppPurchaseServices.Default.ConfirmPurchaseAsync(purchase);
        }

        private async Task ReleaseAsync()
        {
            try
            {
                await InAppPurchaseServices.ShutdownAsync();
            }
            finally
            {
                _isPurchasing = false;
                PurchaseCompleted = null;
                StoreStateCompleted = null;
                lock (InstanceGate)
                {
                    if (ReferenceEquals(_instance, this)) _instance = null;
                }
            }
        }
    }
}
