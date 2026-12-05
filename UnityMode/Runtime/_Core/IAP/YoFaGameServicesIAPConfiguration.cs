using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public sealed class YoFaGameServicesIAPContributor : IYoFaGameServicesModuleContributor
    {
        public GameServiceModule Module => GameServiceModule.IAP;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return InAppPurchaseProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, InAppPurchaseProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.IAP, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            return YoFaGameServicesConfigurationCore.TryGetProviderSelection(providers, platform, InAppPurchaseProviderBuildDefinitions.Get, out selection);
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            return TryGetBuildSelection(platform, out selection) ? ServiceResult.Success() : ServiceResult.Failure(ServiceError.Configuration, "In-app purchase has an unknown or missing provider for " + platform + ".");
        }
    }

    public static class YoFaGameServicesIAPConfiguration
    {
        public static bool UsesReceiverWallet
        {
            get
            {
                YoFaGameServicesInAppPurchaseWalletBackend selection = YoFaGameServicesProjectConfiguration.LoadRequired().InAppPurchaseWalletBackend;
                if (!Enum.IsDefined(typeof(YoFaGameServicesInAppPurchaseWalletBackend), selection)) throw new InvalidOperationException("The IAP wallet backend selection is invalid; no fallback is permitted.");
                return selection == YoFaGameServicesInAppPurchaseWalletBackend.ReceiverServer;
            }
        }

        public static ServiceResult TryCreateReceiverWallet(out IInAppPurchaseWalletBackend backend)
        {
            YoFaGameServicesProjectConfiguration configuration = YoFaGameServicesProjectConfiguration.LoadRequired();
            backend = null;
            if (configuration.InAppPurchaseWalletBackend != YoFaGameServicesInAppPurchaseWalletBackend.ReceiverServer)
                return ServiceResult.Failure(ServiceError.Configuration, "Receiver-server IAP wallet was not explicitly selected.");
            return InAppPurchaseWalletBackends.TryCreate(configuration.InAppPurchaseReceiverBackendId, out backend);
        }

        public static InAppPurchaseWalletContext CreateWalletContext(string userId, string applicationId, InAppPurchaseStore store)
        {
            YoFaGameServicesProjectConfiguration configuration = YoFaGameServicesProjectConfiguration.LoadRequired();
            return new InAppPurchaseWalletContext(userId, configuration.UnityCloudProjectId, configuration.UnityEnvironmentName, applicationId, store);
        }

        public static IReadOnlyList<InAppPurchaseProduct> CreateProducts()
        {
            List<InAppPurchaseProduct> products = new List<InAppPurchaseProduct>();
            foreach (YoFaGameServicesInAppPurchaseProductConfiguration configuredProduct in YoFaGameServicesProjectConfiguration.LoadRequired().InAppPurchaseProducts)
            {
                decimal price;
                if (!configuredProduct.TryGetPrice(out price)) throw new InvalidOperationException("IAP product '" + configuredProduct.DisplayName + "' has an invalid invariant-culture price: '" + configuredProduct.Price + "'.");
                InAppPurchaseProductKind kind = (InAppPurchaseProductKind)configuredProduct.Kind;
                products.Add(new InAppPurchaseProduct(configuredProduct.ProductId, configuredProduct.AppleProductId, configuredProduct.GooglePlayProductId, configuredProduct.Quantity, price, configuredProduct.Currency, kind));
            }

            return products.AsReadOnly();
        }

        public static Task<ServiceResult> Initialize(IEnumerable<InAppPurchaseProduct> products)
        {
            return Initialize(products, InAppPurchaseInitializationPurpose.FreshMetadata);
        }

        public static Task<ServiceResult> Initialize(IEnumerable<InAppPurchaseProduct> products, InAppPurchaseInitializationPurpose purpose)
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            if (InAppPurchaseServices.Default.Status == ServiceStatus.Ready) return Task.FromResult(ServiceResult.Success());
            IReadOnlyDictionary<ServicePlatform, InAppPurchaseProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.IAP, out providers, out error)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, error));
            return InAppPurchaseServices.InitializeAsync(providers, products, purpose);
        }
    }
}
