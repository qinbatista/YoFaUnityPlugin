using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    public static partial class YoFaGamesUnityProviderSession
    {
        /// <summary>Reserves a cold session for either Google account intent before native authentication starts.</summary>
        public static async Task<YoFaGamesUnityProviderRecoveryReservation> AcquireRecoveryReservationAsync()
        {
            await Gate.WaitAsync();
            try
            {
                if (_recoveryReservation != null || _signOutRequested || _unverifiedRecoverySession || HasActiveSessionLeases) return new YoFaGamesUnityProviderRecoveryReservation(ServiceResult.Failure(ServiceError.Pending, "Unity provider session is busy; cold Google account sign-in cannot start."));
                ServiceResult initialization = await InitializeCoreAsync(CancellationToken.None);
                if (!initialization.Succeeded) return new YoFaGamesUnityProviderRecoveryReservation(initialization);
                if (HasCurrentOrCachedPlayer()) return new YoFaGamesUnityProviderRecoveryReservation(ServiceResult.Failure(ServiceError.DuplicateOperation, "Google account sign-in requires a cold Unity session. Existing player credentials retained."));

                _recoveryReservation = new YoFaGamesUnityProviderRecoveryReservation(ServiceResult.Success());
                return _recoveryReservation;
            }
            finally
            {
                Gate.Release();
            }
        }

        /// <summary>Signs into an existing Google-linked player only; no account creation is requested.</summary>
        // code-gate: semantic-boundary=Existing-account recovery explicitly selects CreateAccount=false under the cold session owner.
        public static Task<ServiceResult> RecoverGooglePlayGamesAsync(YoFaGamesUnityProviderRecoveryReservation reservation, string authorizationCode, string googlePlayerId)
        {
            return SignInGooglePlayGamesAccountAsync(reservation, authorizationCode, googlePlayerId, false);
        }

        /// <summary>Signs into the Google-linked player or creates it under the same protected cold session owner.</summary>
        // code-gate: semantic-boundary=Explicit platform account sign-in selects CreateAccount=true without an anonymous fallback.
        public static Task<ServiceResult> SignInOrCreateGooglePlayGamesAsync(YoFaGamesUnityProviderRecoveryReservation reservation, string authorizationCode, string googlePlayerId)
        {
            return SignInGooglePlayGamesAccountAsync(reservation, authorizationCode, googlePlayerId, true);
        }

        private static async Task<ServiceResult> SignInGooglePlayGamesAccountAsync(YoFaGamesUnityProviderRecoveryReservation reservation, string authorizationCode, string googlePlayerId, bool createAccount)
        {
            if (reservation == null || string.IsNullOrWhiteSpace(authorizationCode) || string.IsNullOrWhiteSpace(googlePlayerId)) return ServiceResult.Failure(ServiceError.Configuration, "Google Play Games recovery returned incomplete authorization data.");

            bool started = false;
            bool verified = false;
            int? providerErrorCode = null;
            try
            {
                Task signIn;
                await Gate.WaitAsync();
                try
                {
                    if (!ReferenceEquals(_recoveryReservation, reservation) || reservation.RecoveryStarted) return ServiceResult.Failure(ServiceError.DuplicateOperation, "Google Play Games recovery reservation is no longer available.");
                    if (HasCurrentOrCachedPlayer()) return ServiceResult.Failure(ServiceError.DuplicateOperation, "Existing player credentials appeared before recovery. Existing player retained.");
                    reservation.BeginRecovery();
                    started = true;
                    signIn = AuthenticationService.Instance.SignInWithGooglePlayGamesAsync(authorizationCode, new SignInOptions { CreateAccount = createAccount });
                }
                finally
                {
                    Gate.Release();
                }

                // Do not abandon this task on a facade/native timeout: a late result can still change SDK credentials.
                await signIn;
                PlayerInfo playerInfo = await AuthenticationService.Instance.GetPlayerInfoAsync();
                if (playerInfo == null || !string.Equals(playerInfo.GetGooglePlayGamesId(), googlePlayerId, StringComparison.Ordinal)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Recovered Unity player did not match the authenticated Google Play Games identity. Business operations remain blocked.");

                await Gate.WaitAsync();
                try
                {
                    if (!ReferenceEquals(_recoveryReservation, reservation)) return ServiceResult.Failure(ServiceError.DuplicateOperation, "Google Play Games recovery ownership changed before verification.");
                    ServiceResult capture = CaptureAuthorizedCore(YoFaGamesUnityProviderIdentity.GooglePlayGames);
                    verified = capture.Succeeded;
                    return capture;
                }
                finally
                {
                    Gate.Release();
                }
            }
            catch (RequestFailedException exception)
            {
                providerErrorCode = exception.ErrorCode;
                ServiceError error = exception.ErrorCode == CommonErrorCodes.NotFound ? ServiceError.NotFound : ServiceError.ProviderUnavailable;
                string operation = createAccount ? "Google Play Games account sign-in" : "existing-account recovery";
                return ServiceResult.Failure(error, "Unity Authentication " + operation + " failed (code " + exception.ErrorCode + "). No anonymous fallback was started.");
            }
            catch (Exception exception)
            {
                string operation = createAccount ? "account sign-in" : "existing-account recovery";
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games " + operation + " failed (" + exception.GetType().Name + "). No anonymous fallback was started.");
            }
            finally
            {
                if (started)
                {
                    await Gate.WaitAsync();
                    try
                    {
                        // A failed post-login identity check must not silently adopt the SDK player through anonymous fallback.
                        if (!verified && HasCurrentOrCachedPlayer()) _unverifiedRecoverySession = true;
                        reservation.CompleteRecovery(providerErrorCode);
                    }
                    finally
                    {
                        Gate.Release();
                    }
                }
            }
        }

        internal static async Task ReleaseRecoveryReservationAsync(YoFaGamesUnityProviderRecoveryReservation reservation)
        {
            while (true)
            {
                Task settled;
                await Gate.WaitAsync();
                try
                {
                    if (!ReferenceEquals(_recoveryReservation, reservation)) return;
                    settled = reservation.RecoverySettled;
                    if (settled.IsCompleted)
                    {
                        _recoveryReservation = null;
                        return;
                    }
                }
                finally
                {
                    Gate.Release();
                }
                await settled;
            }
        }

        /// <summary>Links a native Google identity to the current cached/anonymous Unity player without replacing that player's wallet or saves.</summary>
        public static async Task<ServiceResult> LinkGooglePlayGamesAsync(string authorizationCode, string googlePlayerId)
        {
            if (string.IsNullOrWhiteSpace(authorizationCode) || string.IsNullOrWhiteSpace(googlePlayerId)) return ServiceResult.Failure(ServiceError.Configuration, "Google Play Games returned incomplete server authorization data.");

            await Gate.WaitAsync();
            try
            {
                if (_recoveryReservation != null || _unverifiedRecoverySession) return RecoveryPendingResult();
                if (_signOutRequested) return ServiceResult.Failure(ServiceError.Pending, "Unity provider session is waiting for player sign-out.");
                ServiceResult authorization = await EnsureAuthorizedCoreAsync(YoFaGamesUnityProviderIdentity.Anonymous, false, CancellationToken.None);
                if (!authorization.Succeeded) return authorization;

                string originalPlayerId = AuthenticationService.Instance.PlayerId;
                PlayerInfo playerInfo = await AuthenticationService.Instance.GetPlayerInfoAsync();
                string linkedGooglePlayerId = playerInfo?.GetGooglePlayGamesId();
                if (!string.IsNullOrWhiteSpace(linkedGooglePlayerId))
                {
                    if (!string.Equals(linkedGooglePlayerId, googlePlayerId, StringComparison.Ordinal)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The current Unity player is linked to a different Google Play Games account. Existing Unity player retained.");
                }
                else
                {
                    // The link API keeps the current PlayerId. Never replace a cached wallet owner with a platform sign-in or force-link.
                    await AuthenticationService.Instance.LinkWithGooglePlayGamesAsync(authorizationCode);
                }

                if (!string.Equals(originalPlayerId, AuthenticationService.Instance.PlayerId, StringComparison.Ordinal)) return ServiceResult.Failure(ServiceError.Unknown, "Google Play Games linking did not preserve the current Unity PlayerId.");
                return CaptureAuthorizedCore(YoFaGamesUnityProviderIdentity.GooglePlayGames);
            }
            catch (AuthenticationException exception)
            {
                string reason = exception.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked ? "Google Play Games account is already linked to another Unity player" : "Unity Authentication rejected Google Play Games linking";
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, reason + " (code " + exception.ErrorCode + "). Existing Unity player retained.");
            }
            catch (RequestFailedException exception)
            {
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games linking request failed (code " + exception.ErrorCode + "). Existing Unity player retained.");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Google Play Games linking failed (" + exception.GetType().Name + "). Existing Unity player retained.");
            }
            finally
            {
                Gate.Release();
            }
        }

    }
}
