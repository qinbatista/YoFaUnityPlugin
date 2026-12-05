using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication.Providers.UnityAuthentication
{
    /// <summary>Unity Authentication anonymous login. The transient provider delegates to the shared Unity SDK session.</summary>
    public sealed class UnityAuthenticationProvider : IAuthenticationService, IAuthenticationAccountDeletionService
    {
        public Task<ServiceResult> LoginAsync()
        {
            return YoFaGamesUnityProviderSession.LoginWithUnityAuthenticationAsync();
        }

        public Task<ServiceResult> ResumeExistingSessionAsync() => YoFaGamesUnityProviderSession.ResumeExistingSessionAsync();

        public Task<ServiceResult> DeleteAccountAsync(string expectedUserId) => YoFaGamesUnityProviderSession.DeleteAccountAsync(expectedUserId);

        public Task<ServiceResult> SignOutAsync()
        {
            return YoFaGamesUnityProviderSession.SignOutAsync();
        }
    }

    public sealed class UnityAuthenticationProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AuthenticationServices.RegisterProvider(AuthenticationProviderType.UnityAuthentication, () => new UnityAuthenticationProvider());
        }
    }
}
