using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig.Providers.Null
{
    public sealed class NullRemoteConfigProvider : RemoteConfigServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(RemoteConfigConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("Remote Config is explicitly disabled."));
        }

        protected override Task<RemoteConfigFetchResult> FetchExternalAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(RemoteConfigFetchResult.Failure(ServiceError.Disabled, "Remote Config is disabled."));
        }
    }

    public sealed class NullRemoteConfigProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            RemoteConfigServices.RegisterProvider(RemoteConfigProviderType.None, () => new NullRemoteConfigProvider());
        }
    }
}

