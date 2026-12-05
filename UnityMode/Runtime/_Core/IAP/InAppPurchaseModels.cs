using System;
using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public enum InAppPurchaseProductKind
    {
        Consumable,
        NonConsumable,
        Subscription
    }

    /// <summary>Final public outcome of an IAP purchase.</summary>
    public enum InAppPurchaseResultStatus
    {
        Succeeded,
        Failed
    }

    /// <summary>One game product, its two store SKUs, and its deterministic Unity Economy resource ID.</summary>
    public sealed class InAppPurchaseProduct
    {
        public string Id { get; }
        public string AppleProductId { get; }
        public string GooglePlayProductId { get; }
        public string EconomyPurchaseId => YoFaGameServicesProductId.ToEconomyResourceId(Id);
        public int Quantity { get; }
        public decimal Price { get; }
        public string Currency { get; }
        public InAppPurchaseProductKind Kind { get; }
        public bool HasUnityStoreIds => HasId(AppleProductId) && HasId(GooglePlayProductId);
        public bool HasUnityEconomyPurchaseId => YoFaGameServicesProductId.IsCanonicalEconomyResourceId(EconomyPurchaseId);

        public InAppPurchaseProduct(string id, string appleProductId, string googlePlayProductId, int quantity, decimal price, string currency, InAppPurchaseProductKind kind)
        {
            Id = id;
            AppleProductId = appleProductId;
            GooglePlayProductId = googlePlayProductId;
            Quantity = quantity;
            Price = price;
            Currency = currency;
            Kind = kind;
        }

        private static bool HasId(string productId)
        {
            return !string.IsNullOrWhiteSpace(productId) && productId != "UPDATE_ME";
        }

        public static bool IsCanonicalProductId(string productId)
        {
            return YoFaGameServicesProductId.IsCanonical(productId);
        }

        public static string GetProductIdValidationMessage(string productId)
        {
            return YoFaGameServicesProductId.GetValidationMessage(productId);
        }

        // code-gate: semantic-boundary=IAP compatibility API maps its purchase terminology to the canonical Economy resource validator.
        public static bool IsCanonicalEconomyPurchaseId(string purchaseId)
        {
            return YoFaGameServicesProductId.IsCanonicalEconomyResourceId(purchaseId);
        }
    }

    /// <summary>Simple purchase result returned by every provider.</summary>
    public sealed class InAppPurchaseResult
    {
        public string UserId { get; }
        public InAppPurchaseResultStatus Status { get; }
        public bool Succeeded => Status == InAppPurchaseResultStatus.Succeeded;
        public bool Failed => Status == InAppPurchaseResultStatus.Failed;
        public bool RequiresConfirmation { get; }
        public string ProductId { get; }
        public string StoreProductId { get; }
        public ServiceError Error { get; }
        public string Message { get; }
        public string Receipt { get; }
        public string TransactionId { get; }

        private InAppPurchaseResult(string userId, InAppPurchaseResultStatus status, bool requiresConfirmation, string productId, string storeProductId, ServiceError error, string message, string receipt, string transactionId)
        {
            UserId = userId ?? "";
            Status = status;
            RequiresConfirmation = requiresConfirmation;
            ProductId = productId ?? "";
            StoreProductId = storeProductId ?? "";
            Error = error;
            Message = message ?? "";
            Receipt = receipt ?? "";
            TransactionId = transactionId ?? "";
        }

        public static InAppPurchaseResult Pending(string productId, string storeProductId, string receipt, string transactionId, string userId = "")
        {
            return new InAppPurchaseResult(userId, InAppPurchaseResultStatus.Succeeded, true, productId, storeProductId, ServiceError.None, "", receipt, transactionId);
        }

        public static InAppPurchaseResult Completed(string productId, string storeProductId, string receipt, string transactionId, string userId = "")
        {
            return new InAppPurchaseResult(userId, InAppPurchaseResultStatus.Succeeded, false, productId, storeProductId, ServiceError.None, "", receipt, transactionId);
        }

        public static InAppPurchaseResult Failure(string productId, ServiceError error, string message, string userId = "")
        {
            return new InAppPurchaseResult(userId, InAppPurchaseResultStatus.Failed, false, productId, "", error, message, "", "");
        }

        public InAppPurchaseResult Complete()
        {
            return Completed(ProductId, StoreProductId, Receipt, TransactionId, UserId);
        }

        public InAppPurchaseResult WithFailure(ServiceError error, string message)
        {
            return new InAppPurchaseResult(UserId, InAppPurchaseResultStatus.Failed, false, ProductId, StoreProductId, error, message, Receipt, TransactionId);
        }

        public InAppPurchaseResult WithUserId(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId) || UserId == userId) return this;

            return new InAppPurchaseResult(userId, Status, RequiresConfirmation, ProductId, StoreProductId, Error, Message, Receipt, TransactionId);
        }
    }

    /// <summary>Current localized store metadata. Configured prices never replace the store's price.</summary>
    public sealed class InAppPurchaseStoreProduct
    {
        public string ProductId { get; }
        public string StoreProductId { get; }
        public string LocalizedPrice { get; }
        public decimal Price { get; }
        public string Currency { get; }
        public bool AvailableToPurchase { get; }

        /// <summary>A paid offer needs a native amount, display string and three-letter store currency.</summary>
        public bool HasLocalizedPrice => Price > 0m && !string.IsNullOrWhiteSpace(LocalizedPrice) &&
            Currency.Length == 3 && IsCurrencyLetter(Currency[0]) && IsCurrencyLetter(Currency[1]) && IsCurrencyLetter(Currency[2]);

        /// <summary>Preserves native formatting and adds the currency code once for symbols shared by several currencies.</summary>
        public string DisplayPrice
        {
            get
            {
                if (!HasLocalizedPrice) return string.Empty;
                return LocalizedPrice.IndexOf(Currency, StringComparison.Ordinal) >= 0 ? LocalizedPrice : LocalizedPrice + " " + Currency;
            }
        }

        private static bool IsCurrencyLetter(char value) => value >= 'A' && value <= 'Z';

        public InAppPurchaseStoreProduct(string productId, string storeProductId, string localizedPrice, decimal price, string currency, bool availableToPurchase)
        {
            ProductId = productId ?? string.Empty;
            StoreProductId = storeProductId ?? string.Empty;
            LocalizedPrice = localizedPrice ?? string.Empty;
            Price = price;
            Currency = currency ?? string.Empty;
            AvailableToPurchase = availableToPurchase;
        }
    }

    /// <summary>A currency balance read from the provider's server, never a local purchase-quantity grant.</summary>
    public sealed class InAppPurchaseCurrencyBalance
    {
        public string CurrencyId { get; }
        public long Balance { get; }

        public InAppPurchaseCurrencyBalance(string currencyId, long balance)
        {
            CurrencyId = currencyId ?? string.Empty;
            Balance = balance;
        }
    }

    /// <summary>One refresh after pending-order recovery and authoritative wallet readback.</summary>
    public sealed class InAppPurchaseStoreStateResult
    {
        public bool Succeeded { get; }
        public ServiceError Error { get; }
        public string Message { get; }
        public string UserId { get; }
        public bool IsServerAuthoritative { get; }
        public bool HasStoreMetadata { get; }
        /// <summary>The native query included paid and deferred orders; wallet-only reads cannot claim this.</summary>
        public bool HasCompletePurchaseInventory { get; private set; }
        public IReadOnlyList<InAppPurchaseStoreProduct> Products { get; }
        public IReadOnlyList<InAppPurchaseCurrencyBalance> CurrencyBalances { get; }
        public IReadOnlyList<InAppPurchaseResult> RecoveredPurchases { get; }

        private InAppPurchaseStoreStateResult(bool succeeded, ServiceError error, string message, string userId, bool isServerAuthoritative, IReadOnlyList<InAppPurchaseStoreProduct> products, IReadOnlyList<InAppPurchaseCurrencyBalance> currencyBalances, IReadOnlyList<InAppPurchaseResult> recoveredPurchases, bool hasStoreMetadata)
        {
            Succeeded = succeeded;
            Error = error;
            Message = message ?? string.Empty;
            UserId = userId ?? string.Empty;
            IsServerAuthoritative = isServerAuthoritative;
            HasStoreMetadata = hasStoreMetadata;
            Products = products ?? Array.Empty<InAppPurchaseStoreProduct>();
            CurrencyBalances = currencyBalances ?? Array.Empty<InAppPurchaseCurrencyBalance>();
            RecoveredPurchases = recoveredPurchases ?? Array.Empty<InAppPurchaseResult>();
        }

        public static InAppPurchaseStoreStateResult Completed(string userId, IReadOnlyList<InAppPurchaseStoreProduct> products, IReadOnlyList<InAppPurchaseCurrencyBalance> currencyBalances, IReadOnlyList<InAppPurchaseResult> recoveredPurchases, string message = "", bool hasCompletePurchaseInventory = false)
        {
            return new InAppPurchaseStoreStateResult(true, ServiceError.None, message, userId, true, products, currencyBalances, recoveredPurchases, true) { HasCompletePurchaseInventory = hasCompletePurchaseInventory };
        }

        /// <summary>An authenticated wallet read remains useful when native store metadata is unavailable. It never authorizes checkout.</summary>
        public static InAppPurchaseStoreStateResult WalletOnly(string userId, IReadOnlyList<InAppPurchaseCurrencyBalance> currencyBalances, ServiceError storeError, string storeMessage, IReadOnlyList<InAppPurchaseResult> recoveredPurchases = null)
        {
            return new InAppPurchaseStoreStateResult(true, storeError, storeMessage, userId, true, null, currencyBalances, recoveredPurchases, false);
        }

        public static InAppPurchaseStoreStateResult Failure(ServiceError error, string message, string userId = "", IReadOnlyList<InAppPurchaseResult> recoveredPurchases = null)
        {
            return new InAppPurchaseStoreStateResult(false, error, message, userId, false, null, null, recoveredPurchases, false);
        }
    }
}
