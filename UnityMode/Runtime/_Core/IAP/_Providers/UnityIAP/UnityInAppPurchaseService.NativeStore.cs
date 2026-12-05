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
        private void AttachListeners()
        {
            DetachListeners();
            _nativeStoreListeners = new NativeStoreListeners(this, _storeController, _nativeInitializationAttempt);
            _nativeStoreListeners.Attach();
        }

        private void DetachListeners()
        {
            NativeStoreListeners listeners = _nativeStoreListeners;
            _nativeStoreListeners = null;
            _storeConnected = false;
            if (listeners != null) listeners.Detach();
        }

        private void OnStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            _storeConnected = false;
            string message = "Unity IAP store disconnected: " + failure.Message;
            FinishInitialization(ServiceResult.Failure(ServiceError.Unknown, message));
            FailOutstandingRequests(ServiceError.Unknown, message);
        }

        private void OnProductsFetched(List<Product> products)
        {
            NativeInitializationAttempt attempt = _nativeInitializationAttempt;
            if (attempt != null && (attempt.Failed || attempt.Stage != NativeInitializationStage.Products)) return;
            _unityProducts.Clear();
            foreach (Product product in products)
            {
                if (product == null || product.definition == null || string.IsNullOrWhiteSpace(product.definition.id)) continue;
                _unityProducts[product.definition.id] = product;
            }

            if (attempt != null)
            {
                return;
            }

            try
            {
                _storeController.FetchPurchases();
            }
            catch (Exception exception)
            {
                FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP could not fetch existing purchases: " + exception.Message));
            }
        }

        private void OnProductsFetchFailed(ProductFetchFailed failure)
        {
            if (_nativeInitializationAttempt != null && _nativeInitializationAttempt.Stage != NativeInitializationStage.Products) return;
            FinishInitialization(ServiceResult.Failure(ServiceError.Unknown, "Unity IAP could not load products: " + failure.FailureReason));
        }

        private void OnPurchasesFetched(Orders orders)
        {
            if (_nativeInitializationAttempt != null && _nativeInitializationAttempt.Stage != NativeInitializationStage.Purchases) return;
            _hasCompletePurchaseInventory = false;
            if (orders == null || orders.PendingOrders == null || orders.DeferredOrders == null)
            {
                FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP returned no purchase inventory."));
                return;
            }

            _deferredProducts.Clear();
            foreach (DeferredOrder order in orders.DeferredOrders)
            {
                string productId = GetProductId(order);
                InAppPurchaseProduct product;
                if (string.IsNullOrWhiteSpace(productId) || !TryGetProduct(productId, out product))
                {
                    FinishInitialization(ServiceResult.Failure(ServiceError.Configuration, "A deferred store product is missing from the configured catalog."));
                    return;
                }
                _deferredProducts.Add(productId);
            }
            foreach (PendingOrder order in orders.PendingOrders) OnPurchasePending(order);
            _hasCompletePurchaseInventory = true;
            FinishInitialization(ServiceResult.Success());
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            if (_nativeInitializationAttempt != null && _nativeInitializationAttempt.Stage != NativeInitializationStage.Purchases) return;
            FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP could not fetch existing purchases: " + failure.Message));
        }

        private void OnPurchasePending(PendingOrder order)
        {
            string productId = GetProductId(order);
            InAppPurchaseProduct product;
            if (string.IsNullOrWhiteSpace(productId) || !TryGetProduct(productId, out product)) return;

            _deferredProducts.Remove(productId);
            _pendingOrders[productId] = order;
            if (order.Info != null && !string.IsNullOrWhiteSpace(order.Info.TransactionID)) _unfulfilledOrders[order.Info.TransactionID] = order;
            TaskCompletionSource<InAppPurchaseResult> completion;
            if (!_purchaseRequests.TryGetValue(productId, out completion)) return;
            if (_processingPurchases.ContainsKey(productId)) return;

            _processingPurchases.Add(productId, ProcessPendingPurchaseAsync(product, order, completion));
        }

        private async Task ProcessPendingPurchaseAsync(InAppPurchaseProduct product, PendingOrder order, TaskCompletionSource<InAppPurchaseResult> completion)
        {
            InAppPurchaseResult result = InAppPurchaseResult.Failure(product.Id, ServiceError.Unknown, "Unity IAP pending purchase did not start.");
            try
            {
                if (order.Info == null || string.IsNullOrWhiteSpace(order.Info.TransactionID)) result = InAppPurchaseResult.Failure(product.Id, ServiceError.Configuration, "Unity IAP returned no transaction identity.");
                else
                {
                    result = InAppPurchaseResult.Pending(product.Id, GetStoreProductId(product), order.Info.Receipt, order.Info.TransactionID);
                    ServiceResult redemption;
                    if (_walletSession == null) redemption = await RedeemWithEconomyAsync(product, order);
                    else
                    {
                        string appleSignedTransaction = order.Info.Apple == null ? null : order.Info.Apple.jwsRepresentation;
                        InAppPurchaseWalletRequest request = new InAppPurchaseWalletRequest(_walletContext, product.Id, GetStoreProductId(product), order.Info.TransactionID, order.Info.Receipt, appleSignedTransaction);
                        redemption = await _walletSession.FulfillAsync(request);
                    }
                    if (!redemption.Succeeded) result = result.WithFailure(redemption.Error, redemption.Message);
                }
            }
            catch (Exception exception)
            {
                result = result.WithFailure(ServiceError.ProviderUnavailable, "Unity IAP pending purchase failed: " + exception.Message);
            }

            TaskCompletionSource<InAppPurchaseResult> activeCompletion;
            if (!_purchaseRequests.TryGetValue(product.Id, out activeCompletion) || !ReferenceEquals(activeCompletion, completion)) return;

            _purchaseRequests.Remove(product.Id);
            completion.TrySetResult(result);
        }

        private void OnPurchaseDeferred(DeferredOrder order)
        {
            string productId = GetProductId(order);
            InAppPurchaseProduct product;
            if (string.IsNullOrWhiteSpace(productId) || !TryGetProduct(productId, out product)) return;
            _deferredProducts.Add(productId);
            CompletePurchaseFailure(productId, ServiceError.Pending, "Unity IAP deferred the purchase.");
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            ServiceError error = order.FailureReason == PurchaseFailureReason.UserCancelled || order.FailureReason == PurchaseFailureReason.OrderCancelled ? ServiceError.Cancelled : ServiceError.Unknown;
            CompletePurchaseFailure(GetProductId(order), error, "Unity IAP purchase failed (" + order.FailureReason + "): " + order.Details);
        }

        private void OnPurchaseConfirmed(Order order)
        {
            string productId = GetProductId(order);
            if (string.IsNullOrWhiteSpace(productId)) return;

            PurchaseConfirmationRequest request;
            if (!_confirmationRequests.TryGetValue(productId, out request)) return;
            if (order.Info == null || !string.Equals(request.TransactionId, order.Info.TransactionID, StringComparison.Ordinal)) return;

            _confirmationRequests.Remove(productId);
            FailedOrder failedOrder = order as FailedOrder;
            bool alreadyConfirmed = false;
#if UNITY_IOS
            // Older supported 5.4 patches may not expose the named Apple result.
            alreadyConfirmed = failedOrder != null && _walletSession != null && _walletSession.HasFulfilledTransaction(request.TransactionId) &&
                Enum.TryParse("DuplicateTransaction", out PurchaseFailureReason duplicateTransaction) && failedOrder.FailureReason == duplicateTransaction;
#endif
            if (failedOrder == null || alreadyConfirmed)
            {
                PendingOrder currentOrder;
                if (_pendingOrders.TryGetValue(productId, out currentOrder) && currentOrder.Info != null && string.Equals(request.TransactionId, currentOrder.Info.TransactionID, StringComparison.Ordinal)) _pendingOrders.Remove(productId);
                _unfulfilledOrders.Remove(request.TransactionId);
                request.Completion.TrySetResult(ServiceResult.Success());
            }
            else request.Completion.TrySetResult(ServiceResult.Failure(ServiceError.Unknown, "Unity IAP confirmation failed (" + failedOrder.FailureReason + "): " + failedOrder.Details));
        }

        private sealed class NativeStoreListeners
        {
            private readonly UnityInAppPurchaseService _service;
            private readonly StoreController _controller;
            private readonly NativeInitializationAttempt _attempt;
            private bool IsActive => ReferenceEquals(_service._nativeStoreListeners, this) && !_service._retired && ReferenceEquals(_service._storeController, _controller) && ReferenceEquals(_service._nativeInitializationAttempt, _attempt) && (_attempt == null || !_attempt.Failed);

            public NativeStoreListeners(UnityInAppPurchaseService service, StoreController controller, NativeInitializationAttempt attempt)
            {
                _service = service; _controller = controller; _attempt = attempt;
            }

            public void Attach()
            {
                _controller.OnStoreConnected += OnStoreConnected;
                _controller.OnStoreDisconnected += OnStoreDisconnected;
                if (_attempt == null)
                {
                    _controller.OnProductsFetched += OnProductsFetched;
                    _controller.OnProductsFetchFailed += OnProductsFetchFailed;
                }
                _controller.OnPurchasesFetched += OnPurchasesFetched;
                _controller.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
                _controller.OnPurchasePending += OnPurchasePending;
                _controller.OnPurchaseDeferred += OnPurchaseDeferred;
                _controller.OnPurchaseFailed += OnPurchaseFailed;
                _controller.OnPurchaseConfirmed += OnPurchaseConfirmed;
            }

            public void Detach()
            {
                _controller.OnStoreConnected -= OnStoreConnected;
                _controller.OnStoreDisconnected -= OnStoreDisconnected;
                if (_attempt == null)
                {
                    _controller.OnProductsFetched -= OnProductsFetched;
                    _controller.OnProductsFetchFailed -= OnProductsFetchFailed;
                }
                _controller.OnPurchasesFetched -= OnPurchasesFetched;
                _controller.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
                _controller.OnPurchasePending -= OnPurchasePending;
                _controller.OnPurchaseDeferred -= OnPurchaseDeferred;
                _controller.OnPurchaseFailed -= OnPurchaseFailed;
                _controller.OnPurchaseConfirmed -= OnPurchaseConfirmed;
            }

            private void OnStoreConnected() { if (IsActive) _service._storeConnected = true; }
            private void OnStoreDisconnected(StoreConnectionFailureDescription failure) { if (IsActive) _service.OnStoreDisconnected(failure); }
            private void OnProductsFetched(List<Product> products) { if (IsActive) _service.OnProductsFetched(products); }
            private void OnProductsFetchFailed(ProductFetchFailed failure) { if (IsActive) _service.OnProductsFetchFailed(failure); }
            private void OnPurchasesFetched(Orders orders) { if (IsActive) _service.OnPurchasesFetched(orders); }
            private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure) { if (IsActive) _service.OnPurchasesFetchFailed(failure); }
            private void OnPurchasePending(PendingOrder order) { if (IsActive) _service.OnPurchasePending(order); }
            private void OnPurchaseDeferred(DeferredOrder order) { if (IsActive) _service.OnPurchaseDeferred(order); }
            private void OnPurchaseFailed(FailedOrder order) { if (IsActive) _service.OnPurchaseFailed(order); }
            private void OnPurchaseConfirmed(Order order) { if (IsActive) _service.OnPurchaseConfirmed(order); }
        }

    }
}
#endif
