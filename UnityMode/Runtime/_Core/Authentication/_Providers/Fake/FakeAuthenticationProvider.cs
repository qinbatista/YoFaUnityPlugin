using System;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication.Providers.Fake
{
    /// <summary>Editor-only login simulation.</summary>
    public sealed class FakeAuthenticationProvider : IAuthenticationService
    {
        public Task<ServiceResult> LoginAsync()
        {
            YoFaGamesUserId.Set(Guid.NewGuid().ToString("D"));
            return Task.FromResult(ServiceResult.Success());
        }

        public Task<ServiceResult> SignOutAsync()
        {
            YoFaGamesUserId.Clear();
            return Task.FromResult(ServiceResult.Success());
        }

    }

    public sealed class FakeAuthenticationProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AuthenticationServices.RegisterProvider(AuthenticationProviderType.Fake, () => new FakeAuthenticationProvider());
        }
    }
}
