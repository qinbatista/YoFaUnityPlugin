using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication.Providers.Null
{
    public sealed class NullAuthenticationProvider : IAuthenticationService
    {
        public Task<ServiceResult> LoginAsync()
        {
            return Task.FromResult(ServiceResult.Failure(ServiceError.Disabled, "Authentication is disabled."));
        }

        public Task<ServiceResult> SignOutAsync()
        {
            return Task.FromResult(ServiceResult.Failure(ServiceError.Disabled, "Authentication is disabled."));
        }

    }

    public sealed class NullAuthenticationProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AuthenticationServices.RegisterProvider(AuthenticationProviderType.None, () => new NullAuthenticationProvider());
        }
    }
}
