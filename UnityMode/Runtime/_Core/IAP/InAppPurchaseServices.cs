using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public static class InAppPurchaseServices
    {
        private static readonly ProviderRegistry<InAppPurchaseProviderType, IInAppPurchaseService> Providers = new ProviderRegistry<InAppPurchaseProviderType, IInAppPurchaseService>();

        public static IInAppPurchaseService Default { get; private set; } = new UninitializedInAppPurchaseService();
        public static InAppPurchaseProviderType CurrentProviderType { get; private set; } = InAppPurchaseProviderType.None;

        public static void RegisterProvider(InAppPurchaseProviderType providerType, Func<IInAppPurchaseService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, InAppPurchaseProviderType> providerByPlatform, IEnumerable<InAppPurchaseProduct> products)
        {
            return await InitializeAsync(providerByPlatform, products, InAppPurchaseInitializationPurpose.FreshMetadata);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, InAppPurchaseProviderType> providerByPlatform, IEnumerable<InAppPurchaseProduct> products, InAppPurchaseInitializationPurpose purpose)
        {
            if (!Enum.IsDefined(typeof(InAppPurchaseInitializationPurpose), purpose)) return ServiceResult.Failure(ServiceError.Configuration, "The IAP initialization purpose is invalid.");
            ServicePlatform platform = ServicePlatformResolver.Resolve();
            InAppPurchaseProviderType providerType;
            if (providerByPlatform == null || !providerByPlatform.TryGetValue(platform, out providerType)) return ServiceResult.Failure(ServiceError.Configuration, "No in-app purchase provider is configured for " + platform + ".");

            ProviderRegistryBootstrap.EnsureRegistered();
            IInAppPurchaseService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "In-app purchase provider " + providerType + " is not compiled for " + platform + ".");

            Default = provider;
            CurrentProviderType = providerType;
            IInAppPurchasePurposeInitialization purposeInitialization = provider as IInAppPurchasePurposeInitialization;
            return purposeInitialization == null ? await provider.InitializeAsync(products) : await purposeInitialization.InitializeAsync(products, purpose);
        }

        public static async Task ShutdownAsync()
        {
            IInAppPurchaseService provider = Default;
            Default = new UninitializedInAppPurchaseService();
            CurrentProviderType = InAppPurchaseProviderType.None;
            await provider.ShutdownAsync();
        }

        private sealed class UninitializedInAppPurchaseService : IInAppPurchaseService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;
            public string CurrentUserId => "";

            public Task<ServiceResult> InitializeAsync(IEnumerable<InAppPurchaseProduct> products)
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use YoFaGamesIAPController.Instance.Purchase(YoFaGamesServicesProvider.Unity, productId)."));
            }

            public Task<InAppPurchaseResult> PurchaseAsync(string productId)
            {
                return Task.FromResult(InAppPurchaseResult.Failure(productId, ServiceError.NotInitialized, "The IAP provider is not ready."));
            }

            public Task<ServiceResult> ConfirmPurchaseAsync(InAppPurchaseResult purchase)
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "The IAP provider is not ready for confirmation."));
            }

            public Task<InAppPurchaseStoreStateResult> FetchStoreStateAsync()
            {
                return Task.FromResult(InAppPurchaseStoreStateResult.Failure(ServiceError.NotInitialized, "The IAP provider is not ready for store refresh."));
            }

            public Task ShutdownAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
