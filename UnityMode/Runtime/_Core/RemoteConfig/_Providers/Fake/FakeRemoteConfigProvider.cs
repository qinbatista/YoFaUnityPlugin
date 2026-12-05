using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig.Providers.Fake
{
    public sealed class FakeRemoteConfigProvider : RemoteConfigServiceBase
    {
        protected override Task<RemoteConfigFetchResult> FetchExternalAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken)
        {
            IReadOnlyDictionary<string, RemoteConfigValue> values = new Dictionary<string, RemoteConfigValue>();
            return Task.FromResult(RemoteConfigFetchResult.Success(RemoteConfigOrigin.Fake, "editor", "fake-assignment", "fake-config-assignment", values, "Remote Config returned Editor simulation values."));
        }
    }

    public sealed class FakeRemoteConfigProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            RemoteConfigServices.RegisterProvider(RemoteConfigProviderType.Fake, () => new FakeRemoteConfigProvider());
        }
    }
}

