using System;
using System.Threading;
using System.Threading.Tasks;
using Apple.GameKit;
using Unity.Services.Authentication;
using Unity.Services.Core;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication.Providers.AppleGameCenter
{
    /// <summary>Unity Authentication plus Apple Game Center. The only exported value is Unity PlayerId.</summary>
    public sealed class AppleGameCenterAuthenticationProvider : IAuthenticationService, IAuthenticationAccountDeletionService, IAuthenticationLoginDiagnostics
    {
        private static readonly TimeSpan GameCenterOperationTimeout = TimeSpan.FromSeconds(15);

        public AuthenticationLoginStage LoginStage { get; private set; }
        public int? LoginProviderErrorCode { get; private set; }

        public async Task<ServiceResult> LoginAsync()
        {
            try
            {
                LoginProviderErrorCode = null;
                LoginStage = AuthenticationLoginStage.UnityInitialization;
                ServiceResult initialization = await YoFaGamesUnityProviderSession.InitializeAsync();
                if (!initialization.Succeeded) return initialization;

                var authentication = AuthenticationService.Instance;
                if (!YoFaGamesUnityProviderSession.IsAuthorized && authentication.SessionTokenExists)
                {
                    LoginStage = AuthenticationLoginStage.UnitySessionRestore;
                    ServiceResult restored = await YoFaGamesUnityProviderSession.ResumeExistingSessionAsync();
                    if (!restored.Succeeded) return restored;
                }
                string existingPlayer = authentication.IsAuthorized ? authentication.PlayerId : null;
                if (authentication.IsAuthorized && string.IsNullOrWhiteSpace(existingPlayer)) return ChangedPlayer();
                LoginStage = AuthenticationLoginStage.NativeAuthentication;
                GKLocalPlayer localPlayer = await AwaitGameCenterOperationAsync(GKLocalPlayer.Authenticate(), "authenticate a local player");
                if (localPlayer == null || !localPlayer.IsAuthenticated) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Game Center did not authenticate a local player.");

                LoginStage = AuthenticationLoginStage.NativeIdentityVerification;
                Apple.GameKit.Players.GKIdentityVerificationResponse verification = await AwaitGameCenterOperationAsync(localPlayer.FetchItemsForIdentityVerificationSignature(), "fetch identity-verification data");
                if (verification == null || string.IsNullOrWhiteSpace(localPlayer.TeamPlayerId) || string.IsNullOrWhiteSpace(verification.PublicKeyUrl) || verification.GetSignature() == null || verification.GetSalt() == null)
                {
                    return ServiceResult.Failure(ServiceError.Configuration, "Game Center did not return complete identity-verification data.");
                }

                string signature = Convert.ToBase64String(verification.GetSignature());
                string salt = Convert.ToBase64String(verification.GetSalt());
                string teamPlayerId = localPlayer.TeamPlayerId;
                LoginStage = AuthenticationLoginStage.UnityIdentityRead;
                if (existingPlayer != (authentication.IsAuthorized ? authentication.PlayerId : null))
                    return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The current Unity player changed during Game Center authentication.");
                if (existingPlayer != null)
                {
                    PlayerInfo info = await authentication.GetPlayerInfoAsync();
                    if (!SamePlayer(authentication, info, existingPlayer)) return ChangedPlayer();
                    string linkedId = info.GetAppleGameCenterId();
                    if (string.IsNullOrEmpty(linkedId))
                    {
                        LoginStage = AuthenticationLoginStage.UnityAccountLink;
                        try { await authentication.LinkWithAppleGameCenterAsync(signature, teamPlayerId, verification.PublicKeyUrl, salt, verification.Timestamp); }
                        catch (RequestFailedException conflict) when (conflict.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked
                            || conflict.ErrorCode == AuthenticationErrorCodes.AccountLinkLimitExceeded)
                        {
                            // A repeated link may already belong to this player. Only a fresh owner/identity match can succeed.
                            LoginProviderErrorCode = conflict.ErrorCode;
                        }
                        LoginStage = AuthenticationLoginStage.UnityIdentityRead;
                        info = await authentication.GetPlayerInfoAsync();
                        if (!SamePlayer(authentication, info, existingPlayer)) return ChangedPlayer();
                        linkedId = info.GetAppleGameCenterId();
                    }
                    if (!string.Equals(linkedId, teamPlayerId, StringComparison.Ordinal))
                    {
                        if (LoginProviderErrorCode.HasValue) LoginStage = AuthenticationLoginStage.UnityAccountLink;
                        return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity did not confirm this Game Center identity on the existing player.");
                    }
                }
                else
                {
                    LoginStage = AuthenticationLoginStage.UnityAccountSignIn;
                    await authentication.SignInWithAppleGameCenterAsync(signature, teamPlayerId, verification.PublicKeyUrl, salt, verification.Timestamp);
                }

                LoginProviderErrorCode = null;
                LoginStage = AuthenticationLoginStage.UnitySessionCapture;
                return YoFaGamesUnityProviderSession.CaptureAuthorized(YoFaGamesUnityProviderIdentity.AppleGameCenter);
            }
            catch (OperationCanceledException)
            {
                return ServiceResult.Failure(ServiceError.Cancelled, "Apple Game Center login was cancelled.");
            }
            catch (TimeoutException exception)
            {
                return ServiceResult.Failure(ServiceError.TimedOut, exception.Message);
            }
            catch (GameKitException exception)
            {
                if (exception.Code >= int.MinValue && exception.Code <= int.MaxValue) LoginProviderErrorCode = (int)exception.Code;
                ServiceError error = ServiceError.ProviderUnavailable;
                if (exception.IsGKErrorDomain && exception.GKErrorCode == GKErrorCode.Cancelled) error = ServiceError.Cancelled;
                else if (exception.IsGKErrorDomain && (exception.GKErrorCode == GKErrorCode.GameUnrecognized || exception.GKErrorCode == GKErrorCode.NotSupported)) error = ServiceError.Configuration;
                string message = "Apple Game Center native authentication failed: domain=" + exception.Domain + " code=" + exception.Code + ".";
                if (UnityEngine.Debug.isDebugBuild) UnityEngine.Debug.LogWarning("[YOFA_GAMECENTER] " + message);
                return ServiceResult.Failure(error, message);
            }
            catch (RequestFailedException exception)
            {
                LoginProviderErrorCode = exception.ErrorCode;
                bool configuration = exception.ErrorCode == AuthenticationErrorCodes.InvalidProvider || exception.ErrorCode == AuthenticationErrorCodes.InvalidParameters;
                return ServiceResult.Failure(configuration ? ServiceError.Configuration : ServiceError.ProviderUnavailable,
                    "Apple Game Center " + LoginStage + " failed (UGS code " + exception.ErrorCode + ").");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Apple Game Center " + LoginStage + " failed (" + exception.GetType().Name + ").");
            }
        }

        private static bool SamePlayer(Unity.Services.Authentication.IAuthenticationService service, PlayerInfo info, string expected)
            => info != null && info.Id == expected && service.IsAuthorized && service.PlayerId == expected;

        private static ServiceResult ChangedPlayer() => ServiceResult.Failure(ServiceError.ProviderUnavailable, "Unity did not confirm the existing player during Game Center authentication.");

        public Task<ServiceResult> ResumeExistingSessionAsync() => YoFaGamesUnityProviderSession.ResumeExistingSessionAsync();

        public Task<ServiceResult> DeleteAccountAsync(string expectedUserId) => YoFaGamesUnityProviderSession.DeleteAccountAsync(expectedUserId);

        public Task<ServiceResult> SignOutAsync()
        {
            return YoFaGamesUnityProviderSession.SignOutAsync();
        }

        private static async Task<T> AwaitGameCenterOperationAsync<T>(Task<T> operation, string operationName)
            where T : class
        {
            CancellationTokenSource timeoutCancellation = new CancellationTokenSource(GameCenterOperationTimeout);
            try
            {
                Task completed = await Task.WhenAny(operation, Task.Delay(Timeout.InfiniteTimeSpan, timeoutCancellation.Token));
                if (completed == operation) return await operation;
                throw new TimeoutException("Game Center did not " + operationName + " within " + GameCenterOperationTimeout.TotalSeconds + " seconds.");
            }
            finally
            {
                timeoutCancellation.Cancel();
                timeoutCancellation.Dispose();
            }
        }
    }

    public sealed class AppleGameCenterAuthenticationProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AuthenticationServices.RegisterProvider(AuthenticationProviderType.AppleGameCenter, () => new AppleGameCenterAuthenticationProvider());
        }
    }
}
