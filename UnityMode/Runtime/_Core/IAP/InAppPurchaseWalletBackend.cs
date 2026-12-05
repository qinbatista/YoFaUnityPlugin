using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.IAP
{
    public enum InAppPurchaseStore { AppleAppStore, GooglePlay }

    [Flags]
    public enum InAppPurchaseWalletCapabilities
    {
        None = 0,
        CurrentStoreVerification = 1,
        DurableExactlyOnceFulfillment = 2,
        AtomicWalletOperations = 4,
        SafeAccountInitialization = 8,
        VerifiedPlayerBinding = 16,
        AuthoritativeBalanceRead = 32,
        Required = CurrentStoreVerification | DurableExactlyOnceFulfillment | AtomicWalletOperations |
                   SafeAccountInitialization | VerifiedPlayerBinding | AuthoritativeBalanceRead
    }

    /// <summary>Provider correlation only. The server must derive identity from authenticated credentials.</summary>
    public sealed class InAppPurchaseWalletContext
    {
        public string UserId { get; }
        public string CloudProjectId { get; }
        public string EnvironmentName { get; }
        public string ApplicationId { get; }
        public InAppPurchaseStore Store { get; }

        public InAppPurchaseWalletContext(string userId, string cloudProjectId, string environmentName, string applicationId, InAppPurchaseStore store)
        {
            UserId = userId; CloudProjectId = cloudProjectId; EnvironmentName = environmentName;
            ApplicationId = applicationId; Store = store;
        }

        public bool Matches(InAppPurchaseWalletContext other)
        {
            return other != null && Store == other.Store && UserId == other.UserId &&
                   CloudProjectId == other.CloudProjectId && EnvironmentName == other.EnvironmentName && ApplicationId == other.ApplicationId;
        }
    }

    public sealed class InAppPurchaseWalletReadiness
    {
        public ServiceResult Result { get; }
        public InAppPurchaseWalletContext Context { get; }
        public InAppPurchaseWalletCapabilities Capabilities { get; }
        public string StoreAccountBinding { get; }

        public InAppPurchaseWalletReadiness(ServiceResult result, InAppPurchaseWalletContext context, InAppPurchaseWalletCapabilities capabilities, string storeAccountBinding)
        {
            Result = result; Context = context; Capabilities = capabilities; StoreAccountBinding = storeAccountBinding;
        }
    }

    /// <summary>No client grant quantity or wallet value is submitted. Google token is extracted and verified by the server.</summary>
    public sealed class InAppPurchaseWalletRequest
    {
        public InAppPurchaseWalletContext Context { get; }
        public string ProductId { get; }
        public string StoreProductId { get; }
        public string StoreTransactionId { get; }
        public string UnityReceipt { get; }
        public string AppleSignedTransaction { get; }

        public InAppPurchaseWalletRequest(InAppPurchaseWalletContext context, string productId, string storeProductId, string storeTransactionId, string unityReceipt, string appleSignedTransaction)
        {
            Context = context; ProductId = productId; StoreProductId = storeProductId;
            StoreTransactionId = storeTransactionId; UnityReceipt = unityReceipt; AppleSignedTransaction = appleSignedTransaction;
        }
    }

    /// <summary>Durably committed, verified grant evidence; AlreadyCommitted is the same grant, never a second credit.</summary>
    public sealed class InAppPurchaseWalletFulfillment
    {
        public ServiceResult Result { get; }
        public InAppPurchaseWalletContext Context { get; }
        public string ProductId { get; }
        public string StoreProductId { get; }
        public string StoreTransactionId { get; }
        public string GrantId { get; }
        public string WalletRevision { get; }
        public bool AlreadyCommitted { get; }
        public bool IsServerAuthoritative { get; }

        public InAppPurchaseWalletFulfillment(ServiceResult result, InAppPurchaseWalletContext context, string productId, string storeProductId, string storeTransactionId, string grantId, string walletRevision, bool alreadyCommitted, bool isServerAuthoritative)
        {
            Result = result; Context = context; ProductId = productId; StoreProductId = storeProductId;
            StoreTransactionId = storeTransactionId; GrantId = grantId; WalletRevision = walletRevision;
            AlreadyCommitted = alreadyCommitted; IsServerAuthoritative = isServerAuthoritative;
        }
    }

    public sealed class InAppPurchaseWalletSnapshot
    {
        public ServiceResult Result { get; }
        public InAppPurchaseWalletContext Context { get; }
        public string WalletRevision { get; }
        public bool IsServerAuthoritative { get; }
        public string IncludedGrantId { get; }
        public IReadOnlyList<InAppPurchaseCurrencyBalance> Balances { get; }

        public InAppPurchaseWalletSnapshot(ServiceResult result, InAppPurchaseWalletContext context, string walletRevision, bool isServerAuthoritative, IEnumerable<InAppPurchaseCurrencyBalance> balances, string includedGrantId = null)
        {
            Result = result; Context = context; WalletRevision = walletRevision; IsServerAuthoritative = isServerAuthoritative;
            IncludedGrantId = includedGrantId;
            Balances = balances == null ? null : new List<InAppPurchaseCurrencyBalance>(balances).AsReadOnly();
        }
    }

    /// <summary>
    /// Receiver-owned authenticated server adapter. A declaration is not deployment or store acceptance evidence.
    /// Readiness must check the live server/catalog/account, not merely return client configuration flags.
    /// Implementations never locally grant, trust decoded receipts, or manufacture balances on failure.
    /// </summary>
    public interface IInAppPurchaseWalletBackend
    {
        Task<InAppPurchaseWalletReadiness> CheckReadinessAsync(InAppPurchaseWalletContext context, IReadOnlyList<InAppPurchaseProduct> catalog);
        Task<InAppPurchaseWalletFulfillment> FulfillAsync(InAppPurchaseWalletRequest request);
        Task<InAppPurchaseWalletSnapshot> ReadBalancesAsync(InAppPurchaseWalletContext context, string requiredGrantId);
        Task ShutdownAsync();
    }

    /// <summary>
    /// Implement alongside IInAppPurchaseWalletBackend when an account has separate wallet partitions.
    /// A balance refresh reads the receiver's active partition. A transaction read requires its exact grant.
    /// </summary>
    public interface IInAppPurchaseWalletPartitionedBalances { }

    /// <summary>Explicit receiver startup registration, before IAP calls. No fallback to another wallet owner.</summary>
    public static class InAppPurchaseWalletBackends
    {
        private static readonly Dictionary<string, Func<IInAppPurchaseWalletBackend>> Factories = new Dictionary<string, Func<IInAppPurchaseWalletBackend>>(StringComparer.Ordinal);
        private static readonly object Gate = new object();

        public static void Register(string backendId, Func<IInAppPurchaseWalletBackend> factory)
        {
            if (string.IsNullOrWhiteSpace(backendId) || backendId != backendId.Trim()) throw new ArgumentException("An exact nonempty backend ID is required.", nameof(backendId));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            lock (Gate)
            {
                if (Factories.ContainsKey(backendId)) throw new InvalidOperationException("IAP wallet backend is already registered: " + backendId);
                Factories.Add(backendId, factory);
            }
        }

        public static ServiceResult TryCreate(string backendId, out IInAppPurchaseWalletBackend backend)
        {
            backend = null;
            Func<IInAppPurchaseWalletBackend> factory;
            lock (Gate)
            {
                if (string.IsNullOrWhiteSpace(backendId) || !Factories.TryGetValue(backendId, out factory))
                    return ServiceResult.Failure(ServiceError.Configuration, "Receiver-server IAP wallet backend is not registered: " + (backendId ?? string.Empty) + ". No store purchase can start.");
            }
            try { backend = factory(); }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Configuration, "Receiver-server IAP wallet factory failed: " + exception.Message); }
            return backend == null ? ServiceResult.Failure(ServiceError.Configuration, "Receiver-server IAP wallet factory returned no adapter.") : ServiceResult.Success();
        }
    }

    /// <summary>Neutral response gate used by the native provider. It validates correlation, not store cryptography.</summary>
    public sealed class InAppPurchaseWalletSession
    {
        private readonly IInAppPurchaseWalletBackend _backend;
        private readonly InAppPurchaseWalletContext _context;
        private readonly IReadOnlyList<InAppPurchaseProduct> _catalog;
        private bool _ready;
        private bool _retired;
        private string _requiredGrantId;
        private readonly Dictionary<string, string> _fulfilledTransactions = new Dictionary<string, string>(StringComparer.Ordinal);
        public string StoreAccountBinding { get; private set; }

        public InAppPurchaseWalletSession(IInAppPurchaseWalletBackend backend, InAppPurchaseWalletContext context, IEnumerable<InAppPurchaseProduct> catalog)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _catalog = new List<InAppPurchaseProduct>(catalog ?? throw new ArgumentNullException(nameof(catalog))).AsReadOnly();
        }

        public async Task<ServiceResult> CheckReadinessAsync()
        {
            _ready = false;
            if (_retired || !HasValidContext() || _catalog.Count == 0)
                return Invalid("IAP wallet context/catalog is incomplete.");
            InAppPurchaseWalletReadiness readiness = await _backend.CheckReadinessAsync(_context, _catalog);
            if (_retired) return Invalid("Receiver-server IAP wallet was retired.");
            if (readiness == null) return Invalid("Receiver-server IAP wallet returned no readiness result.");
            if (!readiness.Result.Succeeded) return readiness.Result;
            if (!_context.Matches(readiness.Context) || (readiness.Capabilities & InAppPurchaseWalletCapabilities.Required) != InAppPurchaseWalletCapabilities.Required)
                return Invalid("Receiver-server IAP wallet lacks required verified fulfillment/account/wallet capabilities or returned a different owner.");
            Guid appleBinding;
            string binding = readiness.StoreAccountBinding;
            bool validBinding = _context.Store == InAppPurchaseStore.AppleAppStore
                ? Guid.TryParseExact(binding, "D", out appleBinding) && appleBinding != Guid.Empty
                : !string.IsNullOrWhiteSpace(binding) && binding.Length <= 64 && binding == binding.Trim();
            if (!validBinding || (StoreAccountBinding != null && StoreAccountBinding != binding)) return Invalid("Receiver-server IAP wallet account binding is invalid or changed.");
            StoreAccountBinding = binding;
            _ready = true;
            return ServiceResult.Success();
        }

        public async Task<ServiceResult> FulfillAsync(InAppPurchaseWalletRequest request)
        {
            if (!_ready) return Invalid("Receiver-server IAP wallet is not ready.");
            if (request == null || !_context.Matches(request.Context) || string.IsNullOrWhiteSpace(request.ProductId) ||
                string.IsNullOrWhiteSpace(request.StoreProductId) || string.IsNullOrWhiteSpace(request.StoreTransactionId))
                return Invalid("The pending order must identify this wallet, product and transaction.");
            if (_context.Store == InAppPurchaseStore.AppleAppStore)
            {
                if (string.IsNullOrWhiteSpace(request.AppleSignedTransaction))
                    return Invalid("StoreKit supplied no signed transaction (JWS) for the pending Apple order.");
            }
            else if (string.IsNullOrWhiteSpace(request.UnityReceipt))
                return Invalid("Google Play supplied no Unity receipt for the pending order.");
            bool matchesCatalog = false;
            foreach (InAppPurchaseProduct product in _catalog)
            {
                if (product != null && product.Id == request.ProductId &&
                    (_context.Store == InAppPurchaseStore.AppleAppStore ? product.AppleProductId : product.GooglePlayProductId) == request.StoreProductId) matchesCatalog = true;
            }
            if (!matchesCatalog) return Invalid("Store proof does not match the configured product mapping.");
            InAppPurchaseWalletFulfillment fulfillment = await _backend.FulfillAsync(request);
            if (_retired) return Invalid("Receiver-server IAP wallet was retired.");
            if (fulfillment == null) return Invalid("Receiver-server IAP wallet returned no fulfillment result.");
            if (!fulfillment.Result.Succeeded) return fulfillment.Result;
            if (!fulfillment.IsServerAuthoritative || !_context.Matches(fulfillment.Context) ||
                fulfillment.ProductId != request.ProductId || fulfillment.StoreProductId != request.StoreProductId ||
                fulfillment.StoreTransactionId != request.StoreTransactionId || string.IsNullOrWhiteSpace(fulfillment.GrantId) || string.IsNullOrWhiteSpace(fulfillment.WalletRevision))
                return Invalid("Receiver-server IAP fulfillment is unverified, uncommitted, or does not correlate with this pending order.");
            string existingGrant;
            if (_fulfilledTransactions.TryGetValue(request.StoreTransactionId, out existingGrant) && existingGrant != fulfillment.GrantId)
                return Invalid("Receiver-server IAP wallet changed the durable grant identity for a repeated order.");
            _fulfilledTransactions[request.StoreTransactionId] = fulfillment.GrantId;
            _requiredGrantId = fulfillment.GrantId;
            return ServiceResult.Success();
        }

        public bool HasFulfilledTransaction(string storeTransactionId)
        {
            return _ready && !string.IsNullOrWhiteSpace(storeTransactionId) && _fulfilledTransactions.ContainsKey(storeTransactionId);
        }

        public async Task<InAppPurchaseWalletSnapshot> ReadBalancesAsync(string storeTransactionId = null)
        {
            // Reading an authenticated wallet does not authorize a store charge or fulfillment.
            if (_retired || !HasValidContext()) return FailedSnapshot("Receiver-server IAP wallet context is invalid or retired.");
            string requiredGrantId = _backend is IInAppPurchaseWalletPartitionedBalances ? null : _requiredGrantId;
            if (storeTransactionId != null && !_fulfilledTransactions.TryGetValue(storeTransactionId, out requiredGrantId))
                return FailedSnapshot("This store transaction has no verified durable fulfillment in the current operation.");
            InAppPurchaseWalletSnapshot snapshot = await _backend.ReadBalancesAsync(_context, requiredGrantId);
            if (_retired) return FailedSnapshot("Receiver-server IAP wallet was retired.");
            if (snapshot == null) return FailedSnapshot("Receiver-server IAP wallet returned no balance result.");
            if (!snapshot.Result.Succeeded) return snapshot;
            if (!snapshot.IsServerAuthoritative || !_context.Matches(snapshot.Context) || string.IsNullOrWhiteSpace(snapshot.WalletRevision) || snapshot.Balances == null || snapshot.Balances.Count == 0 ||
                (requiredGrantId != null && snapshot.IncludedGrantId != requiredGrantId))
                return FailedSnapshot("Receiver-server IAP wallet returned no authoritative revision/balance for this owner.");
            HashSet<string> currencies = new HashSet<string>(StringComparer.Ordinal);
            foreach (InAppPurchaseCurrencyBalance balance in snapshot.Balances)
            {
                if (balance == null || string.IsNullOrWhiteSpace(balance.CurrencyId) || balance.Balance < 0 || !currencies.Add(balance.CurrencyId))
                    return FailedSnapshot("Receiver-server IAP wallet returned malformed or duplicate currency balances.");
            }
            return snapshot;
        }

        public async Task ShutdownAsync()
        {
            _retired = true;
            _ready = false;
            _fulfilledTransactions.Clear();
            _requiredGrantId = null;
            await _backend.ShutdownAsync();
        }

        private bool HasValidContext()
        {
            return !string.IsNullOrWhiteSpace(_context.UserId) && !string.IsNullOrWhiteSpace(_context.CloudProjectId) &&
                   !string.IsNullOrWhiteSpace(_context.EnvironmentName) && !string.IsNullOrWhiteSpace(_context.ApplicationId) &&
                   Enum.IsDefined(typeof(InAppPurchaseStore), _context.Store);
        }

        private static ServiceResult Invalid(string message) { return ServiceResult.Failure(ServiceError.Configuration, message); }
        private InAppPurchaseWalletSnapshot FailedSnapshot(string message) { return new InAppPurchaseWalletSnapshot(Invalid(message), _context, null, false, null); }
    }
}
