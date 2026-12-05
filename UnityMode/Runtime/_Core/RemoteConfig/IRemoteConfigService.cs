using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public interface IRemoteConfigService
    {
        ServiceStatus Status { get; }
        Task<ServiceResult> InitializeAsync(RemoteConfigConfig config, CancellationToken cancellationToken = default(CancellationToken));
        Task<RemoteConfigFetchResult> FetchAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken = default(CancellationToken));
        Task ShutdownAsync();
    }
}

