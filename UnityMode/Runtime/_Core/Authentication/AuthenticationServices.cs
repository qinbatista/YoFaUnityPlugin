using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    public static class AuthenticationServices
    {
        private static readonly ProviderRegistry<AuthenticationProviderType, IAuthenticationService> Providers = new ProviderRegistry<AuthenticationProviderType, IAuthenticationService>();
        private static readonly SemaphoreSlim OperationGate = new SemaphoreSlim(1, 1);
        private static AuthenticationProviderType _activeProviderType = AuthenticationProviderType.None;

        public static event Action<YoFaGamesAuthenticationLoginCompletedEventArgs> LoginCompleted;
        public static event Action<ServiceResult> SignOutCompleted;

        public static void RegisterProvider(AuthenticationProviderType providerType, Func<IAuthenticationService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static void Login(AuthenticationProviderType providerType)
        {
            RunLogin(providerType, YoFaGamesAuthenticationLoginIntent.PreserveCurrentPlayer);
        }

        // code-gate: semantic-boundary=Public void entry dispatches an explicit intent through Core ownership and its existing completion event.
        // code-gate: semantic-boundary=Public void trigger owns asynchronous login and publishes its Core completion event.
        public static void Login(AuthenticationProviderType providerType, YoFaGamesAuthenticationLoginIntent intent)
        {
            RunLogin(providerType, intent);
        }

        private static async Task<ServiceResult> LoginAsync(AuthenticationProviderType providerType, YoFaGamesAuthenticationLoginIntent intent)
        {
            await OperationGate.WaitAsync();
            try
            {
                YoFaGamesAuthenticationLoginCompletedEventArgs completion = await ExecuteLoginAsync(providerType, intent);
                OnLoginCompleted(completion);
                return completion.Result;
            }
            finally
            {
                OperationGate.Release();
            }
        }

        private static async Task<ServiceResult> SignOutAsync()
        {
            await OperationGate.WaitAsync();
            try
            {
                ServiceResult result = await ExecuteSignOutAsync();
                PublishSignOutCompleted(result);
                return result;
            }
            finally
            {
                OperationGate.Release();
            }
        }

        public static void SignOut()
        {
            RunSignOut();
        }

        /// <summary>Deletes only the confirmed current account; never initializes or creates another player.</summary>
        public static async Task<ServiceResult> DeleteAccountAsync(string expectedUserId)
        {
            await OperationGate.WaitAsync();
            try
            {
                if (string.IsNullOrWhiteSpace(expectedUserId) || YoFaGamesUserId.Value != expectedUserId) return ServiceResult.Failure(ServiceError.Configuration, "The confirmed account is no longer current.");
                ProviderRegistryBootstrap.EnsureRegistered();
                AuthenticationProviderType providerType = _activeProviderType == AuthenticationProviderType.None ? AuthenticationProviderType.UnityAuthentication : _activeProviderType;
                if (!Providers.TryCreate(providerType, out IAuthenticationService provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The account provider is unavailable.");
                IAuthenticationAccountDeletionService deletion = provider as IAuthenticationAccountDeletionService;
                if (deletion == null) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "This provider does not support account deletion.");
                ServiceResult result = await deletion.DeleteAccountAsync(expectedUserId);
                if (result.Succeeded) _activeProviderType = AuthenticationProviderType.None;
                return result;
            }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Unknown, "Account deletion failed: " + exception.GetType().Name); }
            finally { OperationGate.Release(); }
        }

        public static async Task<ServiceResult> ResumeExistingSessionAsync()
        {
            await OperationGate.WaitAsync();
            try
            {
                ProviderRegistryBootstrap.EnsureRegistered();
                if (!Providers.TryCreate(AuthenticationProviderType.UnityAuthentication, out IAuthenticationService provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "The existing-session provider is unavailable.");
                IAuthenticationAccountDeletionService deletion = provider as IAuthenticationAccountDeletionService;
                if (deletion == null) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Existing-session recovery is unsupported.");
                ServiceResult result = await deletion.ResumeExistingSessionAsync();
                if (result.Succeeded) _activeProviderType = AuthenticationProviderType.UnityAuthentication;
                return result;
            }
            finally { OperationGate.Release(); }
        }

        private static async void RunLogin(AuthenticationProviderType providerType, YoFaGamesAuthenticationLoginIntent intent)
        {
            try
            {
                await LoginAsync(providerType, intent);
            }
            catch (Exception exception)
            {
                OnLoginCompleted(new YoFaGamesAuthenticationLoginCompletedEventArgs(providerType, ServiceResult.Failure(ServiceError.Unknown, "Authentication login failed: " + exception.Message), intent));
            }
        }

        private static async void RunSignOut()
        {
            try
            {
                await SignOutAsync();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                PublishSignOutCompleted(ServiceResult.Failure(ServiceError.Unknown, "Authentication sign-out failed: " + exception.Message));
            }
        }

        private static async Task<YoFaGamesAuthenticationLoginCompletedEventArgs> ExecuteLoginAsync(AuthenticationProviderType providerType, YoFaGamesAuthenticationLoginIntent intent)
        {
            try
            {
                ProviderRegistryBootstrap.EnsureRegistered();
                IAuthenticationService provider;
                if (!Providers.TryCreate(providerType, out provider)) return new YoFaGamesAuthenticationLoginCompletedEventArgs(providerType, ServiceResult.Failure(ServiceError.ProviderUnavailable, "Authentication provider " + providerType + " is not compiled for the current platform."), intent);

                try
                {
                    ServiceResult result;
                    int? providerErrorCode = null;
                    AuthenticationLoginStage providerStage = AuthenticationLoginStage.Unspecified;
                    switch (intent)
                    {
                        case YoFaGamesAuthenticationLoginIntent.PreserveCurrentPlayer:
                            result = await provider.LoginAsync();
                            if (provider is IAuthenticationLoginDiagnostics diagnostics)
                            {
                                providerErrorCode = diagnostics.LoginProviderErrorCode;
                                providerStage = diagnostics.LoginStage;
                            }
                            break;
                        case YoFaGamesAuthenticationLoginIntent.RecoverExistingAccount:
                            IAuthenticationExistingAccountRecoveryService recovery = provider as IAuthenticationExistingAccountRecoveryService;
                            if (recovery == null) result = ServiceResult.Failure(ServiceError.ProviderUnavailable, "Authentication provider " + providerType + " does not support existing-account recovery.");
                            else
                            {
                                result = await recovery.RecoverExistingAccountAsync();
                                providerErrorCode = recovery.RecoveryProviderErrorCode;
                            }
                            break;
                        case YoFaGamesAuthenticationLoginIntent.SignInOrCreateAccount:
                            IAuthenticationPlatformAccountSignInService platformSignIn = provider as IAuthenticationPlatformAccountSignInService;
                            if (platformSignIn == null) result = ServiceResult.Failure(ServiceError.ProviderUnavailable, "Authentication provider " + providerType + " does not support platform account sign-in or creation.");
                            else
                            {
                                result = await platformSignIn.SignInOrCreateAccountAsync();
                                providerErrorCode = platformSignIn.SignInProviderErrorCode;
                            }
                            break;
                        default:
                            result = ServiceResult.Failure(ServiceError.Configuration, "Authentication login intent is unsupported.");
                            break;
                    }
                    if (result.Succeeded) _activeProviderType = providerType;
                    return new YoFaGamesAuthenticationLoginCompletedEventArgs(providerType, result, intent, providerErrorCode, providerStage);
                }
                finally
                {
                    provider = null;
                }
            }
            catch (Exception exception)
            {
                return new YoFaGamesAuthenticationLoginCompletedEventArgs(providerType, ServiceResult.Failure(ServiceError.Unknown, "Authentication login failed: " + exception.Message), intent);
            }
        }

        private static async Task<ServiceResult> ExecuteSignOutAsync()
        {
            try
            {
                ProviderRegistryBootstrap.EnsureRegistered();
                AuthenticationProviderType providerType = _activeProviderType == AuthenticationProviderType.None ? AuthenticationProviderType.UnityAuthentication : _activeProviderType;
                IAuthenticationService provider;
                if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Authentication provider " + providerType + " is not compiled for the current platform.");

                try
                {
                    ServiceResult result = await provider.SignOutAsync();
                    if (result.Succeeded) _activeProviderType = AuthenticationProviderType.None;
                    return result;
                }
                finally
                {
                    provider = null;
                }
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Authentication sign-out failed: " + exception.Message);
            }
        }

        private static void OnLoginCompleted(YoFaGamesAuthenticationLoginCompletedEventArgs eventArgs)
        {
            Action<YoFaGamesAuthenticationLoginCompletedEventArgs> listeners = LoginCompleted;
            if (listeners == null) return;

            try
            {
                listeners(eventArgs);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void PublishSignOutCompleted(ServiceResult result)
        {
            Action<ServiceResult> listeners = SignOutCompleted;
            if (listeners == null) return;
            try
            {
                listeners(result);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
