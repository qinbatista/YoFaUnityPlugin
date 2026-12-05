using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    /// <summary>
    /// Unity-provider-only shared session for Unity Authentication, Unity IAP, Unity Cloud Save, and Unity Remote Config.
    /// Explicit Unity login is retained; an IAP, Cloud Save, or Remote Config operation creates anonymous Unity Authentication only when no Unity session exists.
    /// </summary>
    public static partial class YoFaGamesUnityProviderSession
    {
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static readonly object LeaseGate = new object();
        private static bool _runtimeInitialized;
        private static bool _signOutRequested;
        private static YoFaGamesUnityProviderRecoveryReservation _recoveryReservation;
        private static bool _unverifiedRecoverySession;
        private static int _activeSessionLeases;
        private static TaskCompletionSource<bool> _sessionLeasesDrained = CreateCompletedLeaseSignal();

        public static string UserId => YoFaGamesUserId.Value;
        public static YoFaGamesUnityProviderIdentity Identity { get; private set; } = YoFaGamesUnityProviderIdentity.None;
        public static bool IsAuthorized => _recoveryReservation == null && !_unverifiedRecoverySession && _runtimeInitialized && AuthenticationService.Instance.IsAuthorized;
        public static bool HasActiveSessionLeases
        {
            get
            {
                lock (LeaseGate)
                {
                    return _activeSessionLeases > 0;
                }
            }
        }

        /// <summary>Initializes Unity Services for a Unity provider without starting a login.</summary>
        public static async Task<ServiceResult> InitializeAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider initialization was cancelled.");

            bool entered = false;
            try
            {
                await Gate.WaitAsync(cancellationToken);
                entered = true;
                return await InitializeCoreAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider initialization was cancelled.");
            }
            finally
            {
                if (entered) Gate.Release();
            }
        }

        /// <summary>Runs the explicit Unity Authentication login flow and retains that shared session for Unity providers.</summary>
        public static Task<ServiceResult> LoginWithUnityAuthenticationAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            return EnsureAuthorizedAsync(YoFaGamesUnityProviderIdentity.UnityAuthentication, true, cancellationToken);
        }

        /// <summary>Reuses an authorized Unity session, or creates the anonymous Unity fallback for an internal Unity provider operation.</summary>
        public static Task<ServiceResult> EnsureAuthorizedAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            return EnsureAuthorizedAsync(YoFaGamesUnityProviderIdentity.Anonymous, false, cancellationToken);
        }

        /// <summary>Acquires the common Unity session for one IAP, Cloud Save, or Remote Config operation and delays player sign-out until disposal.</summary>
        public static async Task<YoFaGamesUnityProviderSessionLease> AcquireSessionLeaseAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                ServiceResult cancelled = ServiceResult.Failure(ServiceError.Cancelled, "Unity provider authorization was cancelled.");
                return new YoFaGamesUnityProviderSessionLease(cancelled, "");
            }

            bool entered = false;
            try
            {
                await Gate.WaitAsync(cancellationToken);
                entered = true;
                if (_recoveryReservation != null || _unverifiedRecoverySession) return new YoFaGamesUnityProviderSessionLease(RecoveryPendingResult(), "");
                if (_signOutRequested)
                {
                    ServiceResult pending = ServiceResult.Failure(ServiceError.Pending, "Unity provider session is waiting for player sign-out.");
                    return new YoFaGamesUnityProviderSessionLease(pending, "");
                }

                ServiceResult authorization = await EnsureAuthorizedCoreAsync(YoFaGamesUnityProviderIdentity.Anonymous, false, cancellationToken);
                if (!authorization.Succeeded) return new YoFaGamesUnityProviderSessionLease(authorization, "");

                lock (LeaseGate)
                {
                    if (_activeSessionLeases == 0) _sessionLeasesDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _activeSessionLeases++;
                }

                return new YoFaGamesUnityProviderSessionLease(authorization, UserId);
            }
            catch (OperationCanceledException)
            {
                ServiceResult cancelled = ServiceResult.Failure(ServiceError.Cancelled, "Unity provider authorization was cancelled.");
                return new YoFaGamesUnityProviderSessionLease(cancelled, "");
            }
            catch (Exception exception)
            {
                ServiceResult failure = ServiceResult.Failure(ServiceError.Unknown, "Unity provider authorization failed: " + exception.Message);
                return new YoFaGamesUnityProviderSessionLease(failure, "");
            }
            finally
            {
                if (entered) Gate.Release();
            }
        }

        /// <summary>Records the existing PlayerId after a provider-specific Unity Authentication login or link operation.</summary>
        public static ServiceResult CaptureAuthorized(YoFaGamesUnityProviderIdentity identity)
        {
            try
            {
                if (_recoveryReservation != null || _unverifiedRecoverySession) return RecoveryPendingResult();
                return CaptureAuthorizedCore(identity);
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Unity provider session capture failed: " + exception.Message);
            }
        }

        /// <summary>Player-initiated logout waits for active Unity IAP, Cloud Save, and Remote Config work before clearing the shared session.</summary>
        public static async Task<ServiceResult> SignOutAsync()
        {
            Task sessionLeasesDrained;
            try
            {
                await Gate.WaitAsync();
                try
                {
                    if (_recoveryReservation != null) return RecoveryPendingResult();
                    _signOutRequested = true;
                    lock (LeaseGate)
                    {
                        sessionLeasesDrained = _activeSessionLeases == 0 ? Task.CompletedTask : _sessionLeasesDrained.Task;
                    }
                }
                finally
                {
                    Gate.Release();
                }

                await sessionLeasesDrained;
                await Gate.WaitAsync();
                try
                {
                    if (_runtimeInitialized)
                    {
                        if (AuthenticationService.Instance.IsSignedIn)
                        {
                            AuthenticationService.Instance.SignOut(true);
                        }
                        else if (AuthenticationService.Instance.SessionTokenExists)
                        {
                            AuthenticationService.Instance.ClearSessionToken();
                        }
                    }

                    ClearLocalState();
                    return ServiceResult.Success();
                }
                finally
                {
                    _signOutRequested = false;
                    Gate.Release();
                }
            }
            catch (Exception exception)
            {
                _signOutRequested = false;
                return ServiceResult.Failure(ServiceError.Unknown, "Unity provider sign out failed: " + exception.Message);
            }
        }

        public static async Task<ServiceResult> ResumeExistingSessionAsync()
        {
            await Gate.WaitAsync();
            try
            {
                if (_recoveryReservation != null || _signOutRequested || _unverifiedRecoverySession) return ServiceResult.Failure(ServiceError.Pending, "An identity operation is pending.");
                ServiceResult initialized = await InitializeCoreAsync(CancellationToken.None);
                if (!initialized.Succeeded) return initialized;
                if (!AuthenticationService.Instance.IsAuthorized)
                {
                    if (!AuthenticationService.Instance.SessionTokenExists) return ServiceResult.Failure(ServiceError.NotFound, "No existing account session is available.");
                    await AuthenticationService.Instance.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
                }
                return CaptureAuthorizedCore(YoFaGamesUnityProviderIdentity.UnityAuthentication);
            }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Unknown, "Existing account recovery failed: " + exception.GetType().Name); }
            finally { Gate.Release(); }
        }

        /// <summary>Waits for existing business leases and blocks new authorization while deleting the confirmed account.</summary>
        public static async Task<ServiceResult> DeleteAccountAsync(string expectedUserId)
        {
            bool ownsDeletion = false;
            try
            {
                await Gate.WaitAsync();
                Task drained;
                try
                {
                    if (_recoveryReservation != null || _signOutRequested) return ServiceResult.Failure(ServiceError.Pending, "Another identity operation is pending.");
                    if (!_runtimeInitialized || !AuthenticationService.Instance.IsAuthorized || AuthenticationService.Instance.PlayerId != expectedUserId || UserId != expectedUserId) return ServiceResult.Failure(ServiceError.NotInitialized, "Sign into the confirmed account before deleting it.");
                    _signOutRequested = true;
                    ownsDeletion = true;
                    lock (LeaseGate) { drained = _activeSessionLeases == 0 ? Task.CompletedTask : _sessionLeasesDrained.Task; }
                }
                finally { Gate.Release(); }
                await drained;
                await Gate.WaitAsync();
                try
                {
                    if (!AuthenticationService.Instance.IsAuthorized || AuthenticationService.Instance.PlayerId != expectedUserId) return ServiceResult.Failure(ServiceError.Configuration, "The confirmed account changed before deletion.");
                    await AuthenticationService.Instance.DeleteAccountAsync();
                    if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut(true);
                    else if (AuthenticationService.Instance.SessionTokenExists) AuthenticationService.Instance.ClearSessionToken();
                    ClearLocalState();
                    return ServiceResult.Success("The confirmed Unity Authentication account was deleted.");
                }
                finally { Gate.Release(); }
            }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Unknown, "Unity account deletion failed: " + exception.GetType().Name); }
            finally { if (ownsDeletion) _signOutRequested = false; }
        }

        internal static void ReleaseSessionLease()
        {
            lock (LeaseGate)
            {
                if (_activeSessionLeases == 0) return;

                _activeSessionLeases--;
                if (_activeSessionLeases == 0) _sessionLeasesDrained.TrySetResult(true);
            }
        }

        private static async Task<ServiceResult> EnsureAuthorizedAsync(YoFaGamesUnityProviderIdentity requestedIdentity, bool replaceIdentity, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider authorization was cancelled.");

            bool entered = false;
            try
            {
                await Gate.WaitAsync(cancellationToken);
                entered = true;
                return await EnsureAuthorizedCoreAsync(requestedIdentity, replaceIdentity, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider authorization was cancelled.");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Unity provider authorization failed: " + exception.Message);
            }
            finally
            {
                if (entered) Gate.Release();
            }
        }

        private static async Task<ServiceResult> EnsureAuthorizedCoreAsync(YoFaGamesUnityProviderIdentity requestedIdentity, bool replaceIdentity, CancellationToken cancellationToken)
        {
            if (_recoveryReservation != null || _unverifiedRecoverySession) return RecoveryPendingResult();
            if (_signOutRequested) return ServiceResult.Failure(ServiceError.Pending, "Unity provider session is waiting for player sign-out.");
            ServiceResult initialization = await InitializeCoreAsync(cancellationToken);
            if (!initialization.Succeeded) return initialization;

            if (!AuthenticationService.Instance.IsAuthorized) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider authorization was cancelled.");

            YoFaGamesUnityProviderIdentity identity = replaceIdentity || Identity == YoFaGamesUnityProviderIdentity.None ? requestedIdentity : Identity;
            return CaptureAuthorizedCore(identity);
        }

        private static async Task<ServiceResult> InitializeCoreAsync(CancellationToken cancellationToken)
        {
            if (_runtimeInitialized) return ServiceResult.Success();
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "Unity provider initialization was cancelled.");

            ServiceResult runtime = await YoFaGamesUnityProviderRuntime.InitializeAsync();
            if (!runtime.Succeeded) return runtime;

            _runtimeInitialized = true;
            return ServiceResult.Success();
        }

        private static ServiceResult CaptureAuthorizedCore(YoFaGamesUnityProviderIdentity identity)
        {
            if (identity == YoFaGamesUnityProviderIdentity.None) return ServiceResult.Failure(ServiceError.Configuration, "A Unity provider identity is required.");
            if (!_runtimeInitialized) return ServiceResult.Failure(ServiceError.NotInitialized, "Unity provider runtime has not been initialized.");
            if (!AuthenticationService.Instance.IsAuthorized) return ServiceResult.Failure(ServiceError.NotInitialized, "Unity Authentication has no authorized session.");
            if (string.IsNullOrWhiteSpace(AuthenticationService.Instance.PlayerId)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity Authentication returned no PlayerId.");

            YoFaGamesUserId.Set(AuthenticationService.Instance.PlayerId);
            Identity = identity;
            return ServiceResult.Success();
        }

        private static TaskCompletionSource<bool> CreateCompletedLeaseSignal()
        {
            TaskCompletionSource<bool> signal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            signal.TrySetResult(true);
            return signal;
        }

        private static bool HasCurrentOrCachedPlayer()
        {
            return AuthenticationService.Instance.IsSignedIn || AuthenticationService.Instance.IsAuthorized || AuthenticationService.Instance.SessionTokenExists || !string.IsNullOrWhiteSpace(AuthenticationService.Instance.PlayerId) || YoFaGamesUserId.HasValue || Identity != YoFaGamesUnityProviderIdentity.None;
        }

        private static ServiceResult RecoveryPendingResult()
        {
            return ServiceResult.Failure(ServiceError.Pending, "Unity provider session is reserved for cold Google Play Games sign-in or has an unverified returned identity.");
        }

        private static void ClearLocalState()
        {
            Identity = YoFaGamesUnityProviderIdentity.None;
            YoFaGamesUserId.Clear();
            _unverifiedRecoverySession = false;
        }
    }
}
