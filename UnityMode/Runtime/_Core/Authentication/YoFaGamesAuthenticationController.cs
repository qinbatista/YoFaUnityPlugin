using System;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.Authentication;

namespace YoFaUnityPlugin
{
    /// <summary>One shared Authentication entry point. Core publishes login and sign-out completion events.</summary>
    public sealed class YoFaGamesAuthenticationController
    {
        private static readonly YoFaGamesAuthenticationController _instance = new YoFaGamesAuthenticationController();

        private YoFaGamesAuthenticationController()
        {
        }

        public static YoFaGamesAuthenticationController Instance => _instance;
        public string UserId => YoFaGamesUserId.Value;
        public event Action<YoFaGamesAuthenticationLoginCompletedEventArgs> LoginCompleted
        {
            add { AuthenticationServices.LoginCompleted += value; }
            remove { AuthenticationServices.LoginCompleted -= value; }
        }
        public event Action<ServiceResult> SignOutCompleted
        {
            add { AuthenticationServices.SignOutCompleted += value; }
            remove { AuthenticationServices.SignOutCompleted -= value; }
        }

        /// <summary>Unity-only shorthand. Unity means anonymous login when no platform is supplied.</summary>
        // code-gate: semantic-boundary=Public shorthand supplies the documented Anonymous platform default.
        public void Login(YoFaGamesAuthenticationProvider provider)
        {
            AuthenticationServices.Login(ResolveProviderType(provider, YoFaGamesAuthenticationPlatform.Anonymous));
        }

        /// <summary>Starts one provider-neutral Core login. Completion is delivered by AuthenticationServices.LoginCompleted.</summary>
        public void Login(YoFaGamesAuthenticationProvider provider, YoFaGamesAuthenticationPlatform platform)
        {
            AuthenticationServices.Login(ResolveProviderType(provider, platform));
        }

        /// <summary>Starts the selected preserving or cold platform account login; completion includes the explicit intent.</summary>
        public void Login(YoFaGamesAuthenticationProvider provider, YoFaGamesAuthenticationPlatform platform, YoFaGamesAuthenticationLoginIntent intent)
        {
            AuthenticationServices.Login(ResolveProviderType(provider, platform), intent);
        }

        /// <summary>Player-initiated sign out. Completion is delivered by SignOutCompleted.</summary>
        // code-gate: semantic-boundary=Public facade preserves player-initiated sign-out semantics and its shared completion event.
        public void SignOut()
        {
            AuthenticationServices.SignOut();
        }

        /// <summary>After explicit confirmation and game-data cleanup, deletes the same account and clears its local session.</summary>
        public Task<ServiceResult> DeleteAccountAsync(string expectedUserId)
        {
            return AuthenticationServices.DeleteAccountAsync(expectedUserId);
        }

        /// <summary>Resumes only cached credentials. Missing or deleted accounts never create a replacement player.</summary>
        public Task<ServiceResult> ResumeExistingSessionAsync() => AuthenticationServices.ResumeExistingSessionAsync();

        private static AuthenticationProviderType ResolveProviderType(YoFaGamesAuthenticationProvider provider, YoFaGamesAuthenticationPlatform platform)
        {
            if (provider != YoFaGamesAuthenticationProvider.Unity) return AuthenticationProviderType.None;
            switch (platform)
            {
                case YoFaGamesAuthenticationPlatform.Anonymous: return AuthenticationProviderType.UnityAuthentication;
                case YoFaGamesAuthenticationPlatform.AppleGameCenter: return AuthenticationProviderType.AppleGameCenter;
                case YoFaGamesAuthenticationPlatform.GooglePlayGames: return AuthenticationProviderType.GooglePlayGames;
                default: return AuthenticationProviderType.None;
            }
        }
    }
}
