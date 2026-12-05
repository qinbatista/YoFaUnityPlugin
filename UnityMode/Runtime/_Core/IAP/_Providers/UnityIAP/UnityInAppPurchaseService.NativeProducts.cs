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
        /// <summary>Owns the SDK's uncancellable product query independently of a one-shot wallet/provider.</summary>
        private sealed class NativeProductsRequest
        {
            private static readonly object Gate = new object();
            private static readonly Dictionary<IProductService, NativeProductsRequest> Pending = new Dictionary<IProductService, NativeProductsRequest>(new ProductServiceIdentity());
            private readonly IProductService _service;
            private readonly List<ProductDefinition> _definitions;
            private bool _completed;
            private bool _productsAttached;
            private bool _failureAttached;
            public readonly TaskCompletionSource<ServiceResult> Completion = new TaskCompletionSource<ServiceResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            public List<Product> Products { get; private set; }

            private NativeProductsRequest(IProductService service, List<ProductDefinition> definitions)
            {
                _service = service;
                _definitions = new List<ProductDefinition>(definitions);
            }

            public static NativeProductsRequest Acquire(IProductService service, List<ProductDefinition> definitions, InAppPurchaseInitializationPurpose purpose)
            {
                if (service == null) throw new InvalidOperationException("Unity IAP returned no product service.");
                NativeProductsRequest request;
                lock (Gate)
                {
                    if (Pending.TryGetValue(service, out request))
                    {
                        if (request.Matches(definitions)) return request;
                        NativeProductsRequest conflict = new NativeProductsRequest(service, definitions);
                        conflict.Completion.SetResult(ServiceResult.Failure(ServiceError.DuplicateOperation, "Unity IAP is still fetching a different product catalog."));
                        return conflict;
                    }
                    request = new NativeProductsRequest(service, definitions);
                    if (purpose == InAppPurchaseInitializationPurpose.Purchase)
                    {
                        List<Product> availableProducts = ReadAvailableProducts(service, definitions);
                        if (availableProducts != null)
                        {
                            request.Products = availableProducts;
                            request._completed = true;
                            request.Completion.SetResult(ServiceResult.Success());
                            return request;
                        }
                    }
                    Pending.Add(service, request);
                }
                try
                {
                    lock (Gate)
                    {
                        service.OnProductsFetched += request.OnProductsFetched;
                        request._productsAttached = true;
                        service.OnProductsFetchFailed += request.OnProductsFetchFailed;
                        request._failureAttached = true;
                        service.FetchProducts(request._definitions, new NoRetriesPolicy());
                    }
                }
                catch (Exception exception) { request.Complete(ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity IAP could not load products: " + exception.Message), null); }
                return request;
            }

            private static List<Product> ReadAvailableProducts(IProductService service, List<ProductDefinition> definitions)
            {
                // Read only the current store service's SDK-owned products. Never retain a completed catalog in this provider.
                List<Product> products = new List<Product>(definitions.Count);
                foreach (ProductDefinition definition in definitions)
                {
                    Product matchingProduct = null;
                    foreach (Product product in service.GetProducts())
                    {
                        if (product != null && product.definition != null && product.definition.id == definition.id && product.definition.storeSpecificId == definition.storeSpecificId && product.definition.type == definition.type)
                        {
                            matchingProduct = product;
                            break;
                        }
                    }
                    if (matchingProduct == null || !matchingProduct.availableToPurchase) return null;
                    ProductMetadata metadata = matchingProduct.metadata;
                    if (metadata == null || string.IsNullOrWhiteSpace(metadata.isoCurrencyCode) || string.IsNullOrWhiteSpace(metadata.localizedPriceString) || metadata.localizedPrice < 0m) return null;
                    products.Add(matchingProduct);
                }
                return products;
            }

            private bool Matches(List<ProductDefinition> definitions)
            {
                if (_definitions.Count != definitions.Count) return false;
                foreach (ProductDefinition expected in _definitions)
                {
                    bool found = false;
                    foreach (ProductDefinition actual in definitions)
                    {
                        if (actual.id == expected.id && actual.storeSpecificId == expected.storeSpecificId && actual.type == expected.type) { found = true; break; }
                    }
                    if (!found) return false;
                }
                return true;
            }

            private void OnProductsFetched(List<Product> products)
            {
                List<Product> snapshot = products == null ? new List<Product>() : new List<Product>(products);
                foreach (ProductDefinition definition in _definitions)
                {
                    bool found = false;
                    foreach (Product product in snapshot)
                    {
                        if (product != null && product.definition != null && product.definition.id == definition.id && product.definition.storeSpecificId == definition.storeSpecificId) { found = true; break; }
                    }
                    if (!found) { Complete(ServiceResult.Failure(ServiceError.Configuration, "Unity IAP did not return every requested product."), null); return; }
                }
                Complete(ServiceResult.Success(), snapshot);
            }

            private void OnProductsFetchFailed(ProductFetchFailed failure)
            {
                Complete(ServiceResult.Failure(ServiceError.Unknown, "Unity IAP could not load products: " + (failure == null ? "No failure description." : failure.FailureReason)), null);
            }

            private void Complete(ServiceResult result, List<Product> products)
            {
                lock (Gate)
                {
                    if (_completed) return;
                    _completed = true;
                    if (_productsAttached) _service.OnProductsFetched -= OnProductsFetched;
                    if (_failureAttached) _service.OnProductsFetchFailed -= OnProductsFetchFailed;
                    // Only the SDK's one in-flight query outlives an individual bounded attempt.
                    // It retains no provider, session, wallet, order or purchase callback.
                    Pending.Remove(_service);
                    Products = products;
                    Completion.TrySetResult(result);
                }
            }

            private sealed class ProductServiceIdentity : IEqualityComparer<IProductService>
            {
                // code-gate: semantic-boundary=SDK product queries are keyed by service instance identity regardless of vendor value equality.
                public bool Equals(IProductService left, IProductService right) { return ReferenceEquals(left, right); }
                // code-gate: semantic-boundary=The dictionary hash must use the same instance identity as its comparer.
                public int GetHashCode(IProductService service) { return RuntimeHelpers.GetHashCode(service); }
            }
        }

    }
}
#endif
