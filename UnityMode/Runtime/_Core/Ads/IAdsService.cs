using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public interface IAdsService
    {
        ServiceStatus Status { get; }
        AdsCapabilities Capabilities { get; }
        Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken));
        Task<AdShowResult> ShowAsync(string canonicalPlacementId, CancellationToken cancellationToken = default(CancellationToken));
        Task ShutdownAsync();
    }
}
