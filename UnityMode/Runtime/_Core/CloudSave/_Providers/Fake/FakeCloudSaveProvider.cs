using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave.Providers.Fake
{
    public sealed class FakeCloudSaveProvider : CloudSaveServiceBase
    {
        private static readonly Dictionary<string, byte[]> _slots = new Dictionary<string, byte[]>();
        private static readonly Dictionary<string, CloudSaveMetadata> _metadata = new Dictionary<string, CloudSaveMetadata>();

        public override CloudSaveCapabilities Capabilities { get; } = new CloudSaveCapabilities(true, true);

        protected override Task<CloudSaveResult> UploadExternalAsync(string slotName, byte[] data, string hash, string expectedRevision, CancellationToken cancellationToken)
        {
            CloudSaveMetadata currentMetadata;
            if (!string.IsNullOrEmpty(expectedRevision) && _metadata.TryGetValue(slotName, out currentMetadata) && currentMetadata.Revision != expectedRevision)
            {
                return Task.FromResult(CloudSaveResult.Failure(ServiceError.Pending, "Cloud Save revision conflict for " + slotName + "."));
            }

            string revision = (_metadata.ContainsKey(slotName) ? 2 : 1).ToString();
            CloudSaveMetadata metadata = new CloudSaveMetadata(hash, revision);
            _slots[slotName] = (byte[])data.Clone();
            _metadata[slotName] = metadata;
            return Task.FromResult(CloudSaveResult.Success(metadata));
        }

        protected override Task<CloudLoadResult> DownloadExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            byte[] data;
            CloudSaveMetadata metadata;
            if (!_slots.TryGetValue(slotName, out data) || !_metadata.TryGetValue(slotName, out metadata)) return Task.FromResult(CloudLoadResult.Failure(ServiceError.Unknown, "No fake cloud save exists for " + slotName + "."));
            return Task.FromResult(CloudLoadResult.Success((byte[])data.Clone(), metadata));
        }

        protected override Task<CloudSaveResult> DeleteExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            _slots.Remove(slotName);
            _metadata.Remove(slotName);
            return Task.FromResult(CloudSaveResult.Success(new CloudSaveMetadata("", "")));
        }
    }

    public sealed class FakeCloudSaveProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CloudSaveServices.RegisterProvider(CloudSaveProviderType.Fake, () => new FakeCloudSaveProvider());
        }
    }
}
