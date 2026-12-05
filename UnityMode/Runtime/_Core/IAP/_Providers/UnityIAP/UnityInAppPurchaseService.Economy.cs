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
        private async Task<ServiceResult> InitializeEconomyAsync(IEnumerable<InAppPurchaseProduct> products)
        {
            try
            {
                await EconomyService.Instance.Configuration.SyncConfigurationAsync();

                foreach (InAppPurchaseProduct product in products)
                {
                    string economyPurchaseId = GetEconomyPurchaseId(product);
                    RealMoneyPurchaseDefinition economyPurchase = EconomyService.Instance.Configuration.GetRealMoneyPurchase(economyPurchaseId);
                    if (economyPurchase == null) return ServiceResult.Failure(ServiceError.Configuration, "Unity Economy has no real money purchase configured for " + economyPurchaseId + ".");

                    string expectedStoreProductId = GetStoreProductId(product);
                    string configuredStoreProductId = GetEconomyStoreProductId(economyPurchase);
                    if (!string.Equals(expectedStoreProductId, configuredStoreProductId, StringComparison.Ordinal)) return ServiceResult.Failure(ServiceError.Configuration, "Unity Economy store ID does not match " + product.Id + ".");
                }

                return ServiceResult.Success();
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy initialization failed: " + exception.Message);
            }
        }

        // Platform routing is kept in this provider. Editor never enters this file; its Fake provider is selected instead.
        private async Task<ServiceResult> RedeemWithEconomyAsync(InAppPurchaseProduct product, PendingOrder order)
        {
            try
            {
                UnifiedReceipt unifiedReceipt = JsonUtility.FromJson<UnifiedReceipt>(order.Info.Receipt);
                if (unifiedReceipt == null || string.IsNullOrWhiteSpace(unifiedReceipt.Payload)) return ServiceResult.Failure(ServiceError.Configuration, "Unity IAP did not provide a receipt for Economy redemption.");

                ProductMetadata metadata = order.CartOrdered.Items()[0].Product.metadata;
                if (metadata == null || string.IsNullOrWhiteSpace(metadata.isoCurrencyCode) || metadata.localizedPrice < 0m) return ServiceResult.Failure(ServiceError.Configuration, "Unity IAP did not provide a valid localized store price and currency for Economy redemption.");
                // Recovered orders expose current catalog metadata, not a historical transaction price.
                string localCurrency = metadata.isoCurrencyCode.ToUpperInvariant();
                int localCost = checked((int)AnalyticsService.Instance.ConvertCurrencyToMinorUnits(localCurrency, decimal.ToDouble(metadata.localizedPrice)));
                if (metadata.localizedPrice > 0m && localCost <= 0) return ServiceResult.Failure(ServiceError.Configuration, "Unity IAP could not convert the localized store price to minor currency units.");
#if UNITY_IOS
                return await RedeemApplePurchaseAsync(product, unifiedReceipt.Payload, localCost, localCurrency);
#elif UNITY_ANDROID
                return await RedeemGooglePurchaseAsync(product, unifiedReceipt.Payload, localCost, localCurrency);
#else
                return ServiceResult.Failure(ServiceError.UnsupportedPlatform, "Unity Economy redemption is only supported on iOS and Android.");
#endif
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy redemption failed: " + exception.Message);
            }
        }

#if UNITY_IOS
        // iOS only: App Store receipt validation and Economy redemption.
        private static async Task<ServiceResult> RedeemApplePurchaseAsync(InAppPurchaseProduct product, string receipt, int localCost, string localCurrency)
        {
            RedeemAppleAppStorePurchaseArgs arguments = new RedeemAppleAppStorePurchaseArgs(GetEconomyPurchaseId(product), receipt, localCost, localCurrency);
            RedeemAppleAppStorePurchaseResult redemption;
            try
            {
                redemption = await EconomyService.Instance.Purchases.RedeemAppleAppStorePurchaseAsync(arguments);
            }
            catch (EconomyAppleAppStorePurchaseFailedException exception)
            {
                redemption = exception.Data;
            }
            if (redemption == null || redemption.Verification == null) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy returned no Apple redemption result.");
            // A recovered purchase already credited to this player still needs App Store confirmation.
            if (redemption.Verification.Status != AppleVerification.StatusOptions.VALID && redemption.Verification.Status != AppleVerification.StatusOptions.INVALIDALREADYREDEEMED) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy did not validate the Apple purchase.");
            return ServiceResult.Success();
        }
#endif

#if UNITY_ANDROID
        // Android only: Google Play receipt parsing, validation, and Economy redemption.
        private static async Task<ServiceResult> RedeemGooglePurchaseAsync(InAppPurchaseProduct product, string payload, int localCost, string localCurrency)
        {
            GoogleReceiptPayload googleReceipt = JsonUtility.FromJson<GoogleReceiptPayload>(payload);
            if (googleReceipt == null || string.IsNullOrWhiteSpace(googleReceipt.json) || string.IsNullOrWhiteSpace(googleReceipt.signature)) return ServiceResult.Failure(ServiceError.Configuration, "Unity IAP did not provide a Google receipt payload for Economy redemption.");

            RedeemGooglePlayStorePurchaseArgs arguments = new RedeemGooglePlayStorePurchaseArgs(GetEconomyPurchaseId(product), googleReceipt.json, googleReceipt.signature, localCost, localCurrency);
            RedeemGooglePlayPurchaseResult redemption;
            try
            {
                redemption = await EconomyService.Instance.Purchases.RedeemGooglePlayPurchaseAsync(arguments);
            }
            catch (EconomyGooglePlayStorePurchaseFailedException exception)
            {
                redemption = exception.Data;
            }
            if (redemption == null || redemption.Verification == null) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy returned no Google redemption result.");
            // Economy distinguishes another player's receipt; an already-redeemed receipt only needs store confirmation after recovery.
            if (redemption.Verification.Status != GoogleVerification.StatusOptions.VALID && redemption.Verification.Status != GoogleVerification.StatusOptions.INVALIDALREADYREDEEMED) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Economy did not validate the Google purchase.");
            return ServiceResult.Success();
        }
#endif

        private static string GetEconomyPurchaseId(InAppPurchaseProduct product)
        {
            return product.EconomyPurchaseId;
        }

        private static string GetEconomyStoreProductId(RealMoneyPurchaseDefinition purchase)
        {
            if (purchase == null || purchase.StoreIdentifiers == null) return "";
#if UNITY_IOS
            // iOS only: compare the Cloud Economy Apple identifier with the IAP catalog.
            return purchase.StoreIdentifiers.AppleAppStore;
#elif UNITY_ANDROID
            // Android only: compare the Cloud Economy Google Play identifier with the IAP catalog.
            return purchase.StoreIdentifiers.GooglePlayStore;
#else
            return "";
#endif
        }

        private static string GetStoreProductId(InAppPurchaseProduct product)
        {
#if UNITY_IOS
            // iOS only: Unity IAP uses the Apple App Store SKU.
            return product.AppleProductId;
#elif UNITY_ANDROID
            // Android only: Unity IAP uses the Google Play SKU.
            return product.GooglePlayProductId;
#else
            return "";
#endif
        }

        [Serializable]
        private sealed class GoogleReceiptPayload
        {
            public string json;
            public string signature;
        }
    }
}
#endif
