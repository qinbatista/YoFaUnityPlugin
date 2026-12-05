using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication.Providers.GooglePlayGames
{
    /// <summary>Automatic Google Play Games v2 authentication linked to one protected Unity player.</summary>
    public sealed class GooglePlayGamesAuthenticationProvider : IAuthenticationService, IAuthenticationAccountDeletionService, IAuthenticationExistingAccountRecoveryService, IAuthenticationPlatformAccountSignInService
    {
        private static readonly TimeSpan NativeCallbackTimeout = TimeSpan.FromSeconds(15);
        public int? RecoveryProviderErrorCode { get; private set; }
        public int? SignInProviderErrorCode { get; private set; }

        /// <summary>Uses existing-only UGS sign-in without replacing a current or cached player.</summary>
        public Task<ServiceResult> RecoverExistingAccountAsync()
        {
            return SignInColdAccountAsync(false);
        }

        /// <summary>Explicitly permits a Google-linked player to be created only when the shared session is cold.</summary>
        public Task<ServiceResult> SignInOrCreateAccountAsync()
        {
            return SignInColdAccountAsync(true);
        }

        private async Task<ServiceResult> SignInColdAccountAsync(bool createAccount)
        {
            RecoveryProviderErrorCode = null;
            SignInProviderErrorCode = null;
            YoFaGamesUnityProviderRecoveryReservation reservation = null;
            try
            {
                ServiceResult configuration = ValidateConfiguration();
                if (!configuration.Succeeded) return configuration;
                reservation = await YoFaGamesUnityProviderSession.AcquireRecoveryReservationAsync();
                if (!reservation.IsReserved) return reservation.Result;

                SignInStatus status = await AwaitNativeCallbackAsync<SignInStatus>(callback => PlayGamesPlatform.Instance.Authenticate(callback), "automatic authentication", true);
                if (status != SignInStatus.Success)
                {
                    RecoveryProviderErrorCode = (int)status;
                    SignInProviderErrorCode = (int)status;
                    return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games automatic authentication failed: " + status + " (code " + (int)status + "). No Unity player sign-in was started.");
                }
                if (!PlayGamesPlatform.Instance.IsAuthenticated()) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games reported success without an authenticated native player.");
                string googlePlayerId = PlayGamesPlatform.Instance.GetUserId();
                if (string.IsNullOrWhiteSpace(googlePlayerId)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games returned no native player identity.");
                string authorizationCode = await AwaitNativeCallbackAsync<string>(callback => PlayGamesPlatform.Instance.RequestServerSideAccess(false, callback), "server authorization", true);
                if (string.IsNullOrWhiteSpace(authorizationCode)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games returned an empty server authorization code. No Unity player sign-in was started.");

                ServiceResult result;
                if (createAccount) result = await YoFaGamesUnityProviderSession.SignInOrCreateGooglePlayGamesAsync(reservation, authorizationCode, googlePlayerId);
                else result = await YoFaGamesUnityProviderSession.RecoverGooglePlayGamesAsync(reservation, authorizationCode, googlePlayerId);
                RecoveryProviderErrorCode = reservation.ProviderErrorCode;
                SignInProviderErrorCode = reservation.ProviderErrorCode;
                return result;
            }
            catch (TimeoutException exception)
            {
                return ServiceResult.Failure(ServiceError.TimedOut, exception.Message + " No Unity player sign-in was started.");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games cold account sign-in failed (" + exception.GetType().Name + ").");
            }
            finally
            {
                if (reservation != null) await reservation.ReleaseAsync();
            }
        }

        public async Task<ServiceResult> LoginAsync()
        {
            YoFaGamesUnityProviderSessionLease sessionLease = null;
            try
            {
                sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync();
                if (!sessionLease.IsAuthorized) return sessionLease.Result;

                ServiceResult configuration = ValidateConfiguration();
                if (!configuration.Succeeded) return configuration;

                // Authenticate observes the platform's automatic attempt. ManuallyAuthenticate would trigger an interactive retry.
                SignInStatus status = await AwaitNativeCallbackAsync<SignInStatus>(callback => PlayGamesPlatform.Instance.Authenticate(callback), "automatic authentication");
                if (status != SignInStatus.Success) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games automatic authentication failed: " + status + " (code " + (int)status + "). Existing Unity player retained.");
                if (!PlayGamesPlatform.Instance.IsAuthenticated()) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games reported success without an authenticated native player. Existing Unity player retained.");

                string googlePlayerId = PlayGamesPlatform.Instance.GetUserId();
                if (string.IsNullOrWhiteSpace(googlePlayerId)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games returned no native player identity. Existing Unity player retained.");
                string authorizationCode = await AwaitNativeCallbackAsync<string>(callback => PlayGamesPlatform.Instance.RequestServerSideAccess(false, callback), "server authorization");
                if (string.IsNullOrWhiteSpace(authorizationCode)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games returned an empty server authorization code. Check the game's Web OAuth client and Play Games credentials. Existing Unity player retained.");

                return await YoFaGamesUnityProviderSession.LinkGooglePlayGamesAsync(authorizationCode, googlePlayerId);
            }
            catch (TimeoutException exception)
            {
                return ServiceResult.Failure(ServiceError.TimedOut, exception.Message + " Existing Unity player retained.");
            }
            catch (Exception exception)
            {
                // Native credentials and account identifiers never become game-facing error text.
                return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Google Play Games authentication failed (" + exception.GetType().Name + "). Existing Unity player retained.");
            }
            finally
            {
                sessionLease?.Dispose();
            }
        }

        public Task<ServiceResult> ResumeExistingSessionAsync() => YoFaGamesUnityProviderSession.ResumeExistingSessionAsync();

        public Task<ServiceResult> DeleteAccountAsync(string expectedUserId) => YoFaGamesUnityProviderSession.DeleteAccountAsync(expectedUserId);

        public Task<ServiceResult> SignOutAsync()
        {
            return YoFaGamesUnityProviderSession.SignOutAsync();
        }

        private static ServiceResult ValidateConfiguration()
        {
            PlayGamesSettings settings = PlayGamesSettings.LoadInstance();
            long applicationId;
            if (settings == null || !long.TryParse(settings.AppId, NumberStyles.None, CultureInfo.InvariantCulture, out applicationId) || applicationId <= 0) return ServiceResult.Failure(ServiceError.Configuration, "Google Play Games requires the game's real numeric AppId in its PlayGamesSettings Resources asset. Existing Unity player retained.");
            if (string.IsNullOrWhiteSpace(settings.WebClientId)) return ServiceResult.Failure(ServiceError.Configuration, "Google Play Games requires the game's Web OAuth client ID in PlayGamesSettings. Existing Unity player retained.");

            foreach (YoFaGameServicesPlatformConfiguration platform in YoFaGameServicesProjectConfiguration.LoadRequired().Platforms)
            {
                if (platform.Platform != ServicePlatform.AndroidGooglePlay) continue;
                if (string.IsNullOrWhiteSpace(platform.AuthenticationClientId)) return ServiceResult.Failure(ServiceError.Configuration, "Android Google Play AuthenticationClientId must contain the same game-owned Web OAuth client ID configured in Unity Authentication. Existing Unity player retained.");
                if (!string.Equals(platform.AuthenticationClientId, settings.WebClientId, StringComparison.Ordinal)) return ServiceResult.Failure(ServiceError.Configuration, "Google Play Games and the project configuration have different Web OAuth client IDs. Existing Unity player retained.");
                return ServiceResult.Success();
            }

            return ServiceResult.Failure(ServiceError.Configuration, "The project configuration has no Android Google Play authentication row. Existing Unity player retained.");
        }

        private static async Task<T> AwaitNativeCallbackAsync<T>(Action<Action<T>> startOperation, string operationName, bool retainUntilTerminal = false)
        {
            TaskCompletionSource<T> completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenSource timeoutCancellation = new CancellationTokenSource();
            try
            {
                startOperation(value => completion.TrySetResult(value));
                Task timeout = Task.Delay(NativeCallbackTimeout, timeoutCancellation.Token);
                Task completed = await Task.WhenAny(completion.Task, timeout);
                if (completed == completion.Task) return await completion.Task;
                if (retainUntilTerminal)
                {
                    Debug.LogWarning("Google Play Games " + operationName + " exceeded its callback deadline; cold account sign-in remains pending until the native callback settles.");
                    await completion.Task;
                }
                else completion.TrySetCanceled();
                throw new TimeoutException("Google Play Games " + operationName + " did not return a callback within " + NativeCallbackTimeout.TotalSeconds + " seconds.");
            }
            finally
            {
                timeoutCancellation.Cancel();
                timeoutCancellation.Dispose();
            }
        }
    }

    public sealed class GooglePlayGamesAuthenticationProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AuthenticationServices.RegisterProvider(AuthenticationProviderType.GooglePlayGames, () => new GooglePlayGamesAuthenticationProvider());
        }
    }
}
