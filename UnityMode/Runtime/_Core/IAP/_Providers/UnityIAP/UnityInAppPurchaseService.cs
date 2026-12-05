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
    /// <summary>
    /// The real Unity IAP provider. This is the only IAP code that chooses Apple or Google Play IDs.
    /// </summary>
    public sealed partial class UnityInAppPurchaseService : InAppPurchaseServiceBase, IInAppPurchaseQuotedCheckout
    {
        private readonly Dictionary<string, Product> _unityProducts = new Dictionary<string, Product>(StringComparer.Ordinal);
        private readonly Dictionary<string, PendingOrder> _pendingOrders = new Dictionary<string, PendingOrder>(StringComparer.Ordinal);
        private readonly Dictionary<string, PendingOrder> _unfulfilledOrders = new Dictionary<string, PendingOrder>(StringComparer.Ordinal);
        private readonly HashSet<string> _deferredProducts = new HashSet<string>(StringComparer.Ordinal);
        private bool _hasCompletePurchaseInventory;
        private readonly HashSet<string> _checkingPurchaseReadiness = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, TaskCompletionSource<InAppPurchaseResult>> _purchaseRequests = new Dictionary<string, TaskCompletionSource<InAppPurchaseResult>>(StringComparer.Ordinal);
        private readonly Dictionary<string, PurchaseConfirmationRequest> _confirmationRequests = new Dictionary<string, PurchaseConfirmationRequest>(StringComparer.Ordinal);
        private readonly Dictionary<string, Task> _processingPurchases = new Dictionary<string, Task>(StringComparer.Ordinal);

        private StoreController _storeController;
        private bool _storeConnected;
        private TaskCompletionSource<ServiceResult> _initialization;
        private YoFaGamesUnityProviderSessionLease _sessionLease;
        private InAppPurchaseWalletSession _walletSession;
        private InAppPurchaseWalletContext _walletContext;
        private ServiceResult _storeInitializationResult;
        private static readonly TimeSpan NativeConnectTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NativeProductsTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NativePurchasesTimeout = TimeSpan.FromSeconds(10);
        private Func<TimeSpan, CancellationToken, Task> _nativeInitializationDelay = Task.Delay;
        private Func<StoreController> _nativeStoreControllerFactory = () => UnityIAPServices.StoreController();
        private Func<IProductService> _nativeProductServiceFactory = () => UnityIAPServices.DefaultProduct();
        private NativeInitializationAttempt _nativeInitializationAttempt;
        private NativeStoreListeners _nativeStoreListeners;
        private bool _retired;

        public override Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products)
        {
            return InitializeAsync(products, InAppPurchaseInitializationPurpose.FreshMetadata);
        }

        public override async Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products, InAppPurchaseInitializationPurpose purpose)
        {
            if (!Enum.IsDefined(typeof(InAppPurchaseInitializationPurpose), purpose)) return ServiceResult.Failure(ServiceError.Configuration, "The IAP initialization purpose is invalid.");
            if (_retired) return ServiceResult.Failure(ServiceError.Cancelled, "The Unity IAP provider was retired.");
            if (Status == ServiceStatus.Initializing) return ServiceResult.Failure(ServiceError.DuplicateOperation, "Unity IAP initialization is already in progress.");
            ServiceResult validation = await base.InitializeAsync(products);
            if (!validation.Succeeded) return validation;

            Status = ServiceStatus.Initializing;
            try
            {
                List<ProductDefinition> definitions = CreateProductDefinitions(products);
                if (definitions.Count == 0) return FinishInitialization(ServiceResult.Failure(ServiceError.Configuration, "Unity IAP needs at least one product for the current platform."));

                YoFaGamesUnityProviderSessionLease sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync();
                if (_retired)
                {
                    sessionLease.Dispose();
                    return ServiceResult.Failure(ServiceError.Cancelled, "The Unity IAP provider was retired during authentication.");
                }
                if (!sessionLease.IsAuthorized) return FinishInitialization(sessionLease.Result);
                _sessionLease = sessionLease;
                SetCurrentUserId(sessionLease.UserId);

                ServiceResult walletInitialization;
                if (YoFaGameServicesIAPConfiguration.UsesReceiverWallet)
                {
                    IInAppPurchaseWalletBackend backend;
                    walletInitialization = YoFaGameServicesIAPConfiguration.TryCreateReceiverWallet(out backend);
                    if (!walletInitialization.Succeeded) return FinishInitialization(walletInitialization);
#if UNITY_IOS
                    InAppPurchaseStore store = InAppPurchaseStore.AppleAppStore;
#else
                    InAppPurchaseStore store = InAppPurchaseStore.GooglePlay;
#endif
                    _walletContext = YoFaGameServicesIAPConfiguration.CreateWalletContext(CurrentUserId, Application.identifier, store);
                    _walletSession = new InAppPurchaseWalletSession(backend, _walletContext, products);
                    // Native store metadata is independent of the server's permission to fulfill a charge.
                    walletInitialization = ServiceResult.Success();
                }
                else walletInitialization = await InitializeEconomyAsync(products);
                if (!walletInitialization.Succeeded) return FinishInitialization(walletInitialization);
                if (_retired) return ServiceResult.Failure(ServiceError.Cancelled, "The Unity IAP provider was retired during wallet initialization.");

                _storeController = _nativeStoreControllerFactory();
                _initialization = new TaskCompletionSource<ServiceResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                // An authenticated receiver wallet remains readable after native store initialization times out.
                if (_walletSession != null) _nativeInitializationAttempt = new NativeInitializationAttempt(_initialization);
                AttachListeners();
                NativeInitializationAttempt attempt = _nativeInitializationAttempt;
                if (attempt != null)
                {
                    attempt.ConnectionOutcome = ObserveNativeConnectionAsync(_storeController.Connect());
                    ServiceResult connection = await WaitForNativeStageAsync(attempt, attempt.ConnectionOutcome, "Connect", NativeConnectTimeout);
                    if (!connection.Succeeded) return connection;
                    if (!IsNativeAttemptActive(attempt)) return ServiceResult.Failure(ServiceError.Cancelled, "Unity IAP initialization was retired after connecting.");
                    if (!_storeConnected) return FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP completed Connect without a connected store callback."));
                    attempt.Stage = NativeInitializationStage.Products;
                    NativeProductsRequest productsRequest = NativeProductsRequest.Acquire(_nativeProductServiceFactory(), definitions, purpose);
                    ServiceResult fetchedProducts = await WaitForNativeStageAsync(attempt, productsRequest.Completion.Task, "Products", NativeProductsTimeout);
                    if (!fetchedProducts.Succeeded) return fetchedProducts;
                    if (!IsNativeAttemptActive(attempt)) return ServiceResult.Failure(ServiceError.Cancelled, "Unity IAP initialization was retired after fetching products.");
                    OnProductsFetched(productsRequest.Products);
                    attempt.Stage = NativeInitializationStage.Purchases;
                    _storeController.FetchPurchases();
                    return await WaitForNativeStageAsync(attempt, attempt.Completion.Task, "Purchases", NativePurchasesTimeout);
                }
                await _storeController.Connect();
                if (_retired) return ServiceResult.Failure(ServiceError.Cancelled, "The Unity IAP provider was retired while connecting.");
                if (_initialization.Task.IsCompleted) return await _initialization.Task;
                if (!_storeConnected) return FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP completed Connect without a connected store callback."));
                _storeController.FetchProducts(definitions, new NoRetriesPolicy());
                return await _initialization.Task;
            }
            catch (Exception exception)
            {
                return FinishInitialization(ServiceResult.Failure(ServiceError.Unknown, "Unity IAP initialization failed: " + exception.Message));
            }
        }

        public Task<InAppPurchaseResult> PurchaseDisplayedProductAsync(InAppPurchaseStoreProduct displayedProduct, string expectedUserId, CancellationToken checkoutCancellation)
        {
            string productId = displayedProduct?.ProductId;
            if (Status != ServiceStatus.Ready || string.IsNullOrWhiteSpace(productId) || !TryGetProduct(productId, out InAppPurchaseProduct product))
                return Task.FromResult(InAppPurchaseResult.Failure(productId, ServiceError.NotInitialized, "Refresh this store product before buying."));
            return PurchaseProductAsync(product, displayedProduct, expectedUserId, checkoutCancellation);
        }

        protected override Task<InAppPurchaseResult> PurchaseProductAsync(InAppPurchaseProduct product)
        {
            return PurchaseProductAsync(product, null, null, CancellationToken.None);
        }

        private async Task<InAppPurchaseResult> PurchaseProductAsync(InAppPurchaseProduct product, InAppPurchaseStoreProduct displayedProduct, string expectedUserId, CancellationToken checkoutCancellation)
        {
            Product unityProduct;
            if (!_unityProducts.TryGetValue(product.Id, out unityProduct)) return InAppPurchaseResult.Failure(product.Id, ServiceError.Configuration, "Unity IAP did not load " + product.Id + ".");
            if (_purchaseRequests.ContainsKey(product.Id) || _checkingPurchaseReadiness.Contains(product.Id))
                return InAppPurchaseResult.Failure(product.Id, ServiceError.DuplicateOperation, "A purchase is already in progress for " + product.Id + ".");
            if (_walletSession != null)
            {
                // A native pending callback must only see requests that passed wallet readiness.
                _checkingPurchaseReadiness.Add(product.Id);
                try
                {
                    ServiceResult readiness = await _walletSession.CheckReadinessAsync();
                    if (!readiness.Succeeded) return InAppPurchaseResult.Failure(product.Id, readiness.Error, readiness.Message);
                }
                finally { _checkingPurchaseReadiness.Remove(product.Id); }
            }

            TaskCompletionSource<InAppPurchaseResult> completion = new TaskCompletionSource<InAppPurchaseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _purchaseRequests.Add(product.Id, completion);
            try
            {
                PendingOrder existingOrder;
                if (_pendingOrders.TryGetValue(product.Id, out existingOrder)) OnPurchasePending(existingOrder);
                else
                {
                    if (displayedProduct != null)
                    {
                        if (product.Kind == InAppPurchaseProductKind.Subscription)
                        {
                            _purchaseRequests.Remove(product.Id);
                            return InAppPurchaseResult.Failure(product.Id, ServiceError.UnsupportedPlatform, "A subscription requires a quote for its billing terms and offer.");
                        }
                        // Re-read the native object after the wallet await. Pass this very object to the sheet.
                        unityProduct = GetMatchingCheckoutProduct(product, displayedProduct, expectedUserId, checkoutCancellation);
                        if (unityProduct == null)
                        {
                            _purchaseRequests.Remove(product.Id);
                            return InAppPurchaseResult.Failure(product.Id, ServiceError.Cancelled, "The offer or buying session changed. Refresh the store before buying.");
                        }
                    }
                    if (_walletSession != null)
                    {
                        ServiceResult binding = ApplyWalletAccountBinding();
                        if (!binding.Succeeded)
                        {
                            _purchaseRequests.Remove(product.Id);
                            return InAppPurchaseResult.Failure(product.Id, binding.Error, binding.Message);
                        }
                    }
                    _storeController.PurchaseProduct(unityProduct);
                }
            }
            catch (Exception exception)
            {
                _purchaseRequests.Remove(product.Id);
                completion.TrySetResult(InAppPurchaseResult.Failure(product.Id, ServiceError.Unknown, "Unity IAP could not start the purchase: " + exception.Message));
            }

            try { return await completion.Task; }
            finally { _processingPurchases.Remove(product.Id); }
        }

        private Product GetMatchingCheckoutProduct(InAppPurchaseProduct configured, InAppPurchaseStoreProduct displayed, string expectedUserId, CancellationToken cancellation)
        {
            if (cancellation.IsCancellationRequested || _retired || !_storeConnected || !_hasCompletePurchaseInventory ||
                _deferredProducts.Contains(configured.Id) || string.IsNullOrWhiteSpace(expectedUserId) ||
                expectedUserId != CurrentUserId || expectedUserId != YoFaGamesUserId.Value)
                return null;
            Product current = _storeController.GetProductById(configured.Id);
            ProductMetadata metadata = current?.metadata;
            if (!displayed.HasLocalizedPrice || !displayed.AvailableToPurchase || metadata == null || !current.availableToPurchase ||
                current.definition?.id != configured.Id || current.definition.type != ToUnityProductType(configured.Kind) ||
                current.definition.storeSpecificId != GetStoreProductId(configured) ||
                current.definition.storeSpecificId != displayed.StoreProductId) return null;
            return metadata.localizedPrice == displayed.Price && metadata.isoCurrencyCode == displayed.Currency &&
                metadata.localizedPriceString == displayed.LocalizedPrice ? current : null;
        }

        public override Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase)
        {
            if (purchase == null || !purchase.Succeeded || !purchase.RequiresConfirmation) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "A pending Unity IAP purchase is required."));
            if (Status != ServiceStatus.Ready) return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Unity IAP is not initialized."));

            if (string.IsNullOrWhiteSpace(purchase.TransactionId) || !_unfulfilledOrders.TryGetValue(purchase.TransactionId, out PendingOrder pendingOrder)) return Task.FromResult(ServiceResult.Failure(ServiceError.Pending, "The original Unity IAP transaction is not pending."));
            if (pendingOrder.Info == null || !string.Equals(purchase.TransactionId, pendingOrder.Info.TransactionID, StringComparison.Ordinal) || !string.Equals(purchase.ProductId, GetProductId(pendingOrder), StringComparison.Ordinal)) return Task.FromResult(ServiceResult.Failure(ServiceError.Pending, "The pending Unity IAP transaction changed before confirmation."));
            if (_walletSession != null && !_walletSession.HasFulfilledTransaction(purchase.TransactionId)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "The receiver server has not verified and durably fulfilled this pending store transaction."));
            if (_confirmationRequests.ContainsKey(purchase.ProductId)) return Task.FromResult(ServiceResult.Failure(ServiceError.DuplicateOperation, "Confirmation is already in progress for " + purchase.ProductId + "."));

            TaskCompletionSource<ServiceResult> completion = new TaskCompletionSource<ServiceResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _confirmationRequests.Add(purchase.ProductId, new PurchaseConfirmationRequest(purchase.TransactionId, completion));
            try
            {
                _storeController.ConfirmPurchase(pendingOrder);
            }
            catch (Exception exception)
            {
                _confirmationRequests.Remove(purchase.ProductId);
                completion.TrySetResult(ServiceResult.Failure(ServiceError.Unknown, "Unity IAP could not confirm the purchase: " + exception.Message));
            }

            return _walletSession == null ? completion.Task : ConfirmAndReadWalletAsync(completion.Task, purchase.TransactionId);
        }

        private async Task<ServiceResult> ConfirmAndReadWalletAsync(Task<ServiceResult> confirmation, string storeTransactionId)
        {
            ServiceResult result = await confirmation;
            if (!result.Succeeded) return result;
            // Native confirmation and durable server fulfillment are complete. The caller's account now owns wallet-read retry.
            try
            {
                ServiceResult readback = (await _walletSession.ReadBalancesAsync(storeTransactionId)).Result;
                return readback.Succeeded ? result : ServiceResult.Success("Store confirmed; authoritative wallet readback is pending.");
            }
            catch (Exception) { return ServiceResult.Success("Store confirmed; authoritative wallet readback is pending."); }
        }

        private ServiceResult ApplyWalletAccountBinding()
        {
#if UNITY_IOS
            if (_storeController.AppleStoreExtendedService == null) return ServiceResult.Failure(ServiceError.Configuration, "Apple store account binding is unavailable; purchase was not started.");
            _storeController.AppleStoreExtendedService.SetAppAccountToken(Guid.Parse(_walletSession.StoreAccountBinding));
#else
            if (_storeController.GooglePlayStoreExtendedService == null) return ServiceResult.Failure(ServiceError.Configuration, "Google Play account binding is unavailable; purchase was not started.");
            _storeController.GooglePlayStoreExtendedService.SetObfuscatedAccountId(_walletSession.StoreAccountBinding);
#endif
            return ServiceResult.Success();
        }

        public override async Task ShutdownAsync()
        {
            _retired = true;
            if (_nativeInitializationAttempt != null) _nativeInitializationAttempt.Failed = true;
            if (_initialization != null) _initialization.TrySetResult(ServiceResult.Failure(ServiceError.Cancelled, "Unity IAP shut down during initialization."));
            DetachListeners();
            FailOutstandingRequests(ServiceError.Cancelled, "Unity IAP shut down before the operation completed.");
            await Task.WhenAll(_processingPurchases.Values);
            _processingPurchases.Clear();
            _unityProducts.Clear();
            _pendingOrders.Clear();
            _unfulfilledOrders.Clear();
            _deferredProducts.Clear();
            _hasCompletePurchaseInventory = false;
            _storeController = null;
            _initialization = null;
            _nativeInitializationAttempt = null;
            InAppPurchaseWalletSession walletSession = _walletSession;
            _walletSession = null;
            _walletContext = null;
            try { if (walletSession != null) await walletSession.ShutdownAsync(); }
            finally
            {
                ReleaseSessionLease();
                await base.ShutdownAsync();
            }
        }

        private List<ProductDefinition> CreateProductDefinitions(IEnumerable<InAppPurchaseProduct> products)
        {
            List<ProductDefinition> definitions = new List<ProductDefinition>();
            foreach (InAppPurchaseProduct product in products)
            {
                string storeProductId = GetStoreProductId(product);
                if (string.IsNullOrWhiteSpace(storeProductId) || storeProductId == "UPDATE_ME") continue;
                definitions.Add(new ProductDefinition(product.Id, storeProductId, ToUnityProductType(product.Kind)));
            }

            return definitions;
        }

        private ServiceResult FinishInitialization(ServiceResult result)
        {
            if (_retired) return ServiceResult.Failure(ServiceError.Cancelled, "The Unity IAP provider was retired.");
            NativeInitializationAttempt attempt = _nativeInitializationAttempt;
            if (attempt != null)
            {
                if (attempt.Failed) return _storeInitializationResult;
                attempt.Failed = !result.Succeeded;
                if (result.Succeeded) attempt.Stage = NativeInitializationStage.Completed;
            }
            Status = result.Succeeded ? ServiceStatus.Ready : ServiceStatus.Failed;
            _storeInitializationResult = result;
            if (!result.Succeeded && attempt != null)
            {
                DetachListeners();
                FailOutstandingRequests(result.Error, result.Message);
            }
            if (!result.Succeeded && attempt == null && _processingPurchases.Count == 0) ReleaseSessionLease();
            if (_initialization != null) _initialization.TrySetResult(result);
            return result;
        }

        private bool IsNativeAttemptActive(NativeInitializationAttempt attempt)
        {
            return !_retired && ReferenceEquals(attempt, _nativeInitializationAttempt) && !attempt.Failed;
        }

        private async Task<ServiceResult> WaitForNativeStageAsync(NativeInitializationAttempt attempt, Task<ServiceResult> stage, string stageName, TimeSpan timeout)
        {
            using (CancellationTokenSource delayCancellation = new CancellationTokenSource())
            {
                Task deadline = _nativeInitializationDelay(timeout, delayCancellation.Token);
                Task winner = await Task.WhenAny(stage, attempt.Completion.Task, deadline);
                delayCancellation.Cancel();
                if (attempt.Completion.Task.IsCompleted) return await attempt.Completion.Task;
                if (_retired || !ReferenceEquals(attempt, _nativeInitializationAttempt)) return ServiceResult.Failure(ServiceError.Cancelled, "Unity IAP initialization was retired.");
                if (winner == deadline && !stage.IsCompleted) return FinishInitialization(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP " + stageName + " initialization timed out after " + timeout.TotalSeconds + " seconds; the authenticated wallet remains readable."));
                ServiceResult result = await stage;
                return result.Succeeded ? result : FinishInitialization(result);
            }
        }

        private static async Task<ServiceResult> ObserveNativeConnectionAsync(Task connection)
        {
            // StoreController exposes no cancellation. Retain and observe its outcome even if our bounded attempt has ended.
            try { await connection; return ServiceResult.Success(); }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP could not connect: " + exception.Message); }
        }

        private enum NativeInitializationStage { Connect, Products, Purchases, Completed }

        private sealed class NativeInitializationAttempt
        {
            public readonly TaskCompletionSource<ServiceResult> Completion;
            public Task<ServiceResult> ConnectionOutcome;
            public NativeInitializationStage Stage = NativeInitializationStage.Connect;
            public bool Failed;

            public NativeInitializationAttempt(TaskCompletionSource<ServiceResult> completion) { Completion = completion; }
        }

        private void ReleaseSessionLease()
        {
            YoFaGamesUnityProviderSessionLease sessionLease = _sessionLease;
            _sessionLease = null;
            if (sessionLease != null) sessionLease.Dispose();
        }

        private void CompletePurchaseFailure(string productId, ServiceError error, string message)
        {
            if (string.IsNullOrWhiteSpace(productId)) return;

            TaskCompletionSource<InAppPurchaseResult> completion;
            if (!_purchaseRequests.TryGetValue(productId, out completion)) return;

            _purchaseRequests.Remove(productId);
            completion.TrySetResult(InAppPurchaseResult.Failure(productId, error, message));
        }

        private void FailOutstandingRequests(ServiceError error, string message)
        {
            foreach (KeyValuePair<string, TaskCompletionSource<InAppPurchaseResult>> request in _purchaseRequests) request.Value.TrySetResult(InAppPurchaseResult.Failure(request.Key, error, message));
            foreach (KeyValuePair<string, PurchaseConfirmationRequest> request in _confirmationRequests) request.Value.Completion.TrySetResult(ServiceResult.Failure(error, message));
            _purchaseRequests.Clear();
            _confirmationRequests.Clear();
        }

        private static ProductType ToUnityProductType(InAppPurchaseProductKind kind)
        {
            switch (kind)
            {
                case InAppPurchaseProductKind.NonConsumable:
                    return ProductType.NonConsumable;
                case InAppPurchaseProductKind.Subscription:
                    return ProductType.Subscription;
                default:
                    return ProductType.Consumable;
            }
        }

        private static string GetProductId(Order order)
        {
            if (order == null || order.CartOrdered == null) return "";
            IReadOnlyList<CartItem> items = order.CartOrdered.Items();
            if (items == null || items.Count == 0 || items[0] == null || items[0].Product == null || items[0].Product.definition == null) return "";
            return items[0].Product.definition.id;
        }

        private sealed class PurchaseConfirmationRequest
        {
            public string TransactionId { get; }
            public TaskCompletionSource<ServiceResult> Completion { get; }

            public PurchaseConfirmationRequest(string transactionId, TaskCompletionSource<ServiceResult> completion)
            {
                TransactionId = transactionId;
                Completion = completion;
            }
        }

    }

    public sealed class UnityInAppPurchaseServiceRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            InAppPurchaseServices.RegisterProvider(InAppPurchaseProviderType.UnityInAppPurchase, () => new UnityInAppPurchaseService());
        }
    }
}
#endif
