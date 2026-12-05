using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave.Providers.Null
{
    public sealed class NullCloudSaveProvider : CloudSaveServiceBase
    {
        public override Task<ServiceResult> InitializeAsync(CloudSaveConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            Status = ServiceStatus.Disabled;
            return Task.FromResult(ServiceResult.Success("Cloud Save is explicitly disabled."));
        }

        protected override Task<CloudSaveResult> UploadExternalAsync(string slotName, byte[] data, string hash, string expectedRevision, CancellationToken cancellationToken)
        {
            return Task.FromResult(CloudSaveResult.Failure(ServiceError.Disabled, "Cloud Save is disabled."));
        }

        protected override Task<CloudLoadResult> DownloadExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            return Task.FromResult(CloudLoadResult.Failure(ServiceError.Disabled, "Cloud Save is disabled."));
        }
    }

    public sealed class NullCloudSaveProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CloudSaveServices.RegisterProvider(CloudSaveProviderType.None, () => new NullCloudSaveProvider());
        }
    }
}
