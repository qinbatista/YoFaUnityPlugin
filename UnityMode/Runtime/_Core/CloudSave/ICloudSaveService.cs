using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public interface ICloudSaveService
    {
        ServiceStatus Status { get; }
        CloudSaveCapabilities Capabilities { get; }
        Task<ServiceResult> InitializeAsync(CloudSaveConfig config, CancellationToken cancellationToken = default(CancellationToken));
        Task<CloudSaveResult> UploadAsync(string slotName, byte[] data, string expectedRevision = null, CancellationToken cancellationToken = default(CancellationToken));
        Task<CloudLoadResult> DownloadAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken));
        Task<CloudSaveResult> DeleteAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken));
        Task ShutdownAsync();
    }
}
