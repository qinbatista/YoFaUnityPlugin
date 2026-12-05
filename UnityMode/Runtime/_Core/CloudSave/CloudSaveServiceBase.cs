using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    /// <summary>
    /// Reusable cloud transport base. It intentionally accepts already serialized bytes; game save schema stays game-owned.
    /// </summary>
    public abstract class CloudSaveServiceBase : ICloudSaveService
    {
        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;
        public virtual CloudSaveCapabilities Capabilities { get; } = new CloudSaveCapabilities(false, false);

        public virtual Task<ServiceResult> InitializeAsync(CloudSaveConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(ServiceResult.Failure(ServiceError.Cancelled, "Cloud Save initialization was cancelled."));
            if (config == null) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Cloud Save configuration is required."));

            Status = ServiceStatus.Ready;
            return Task.FromResult(ServiceResult.Success());
        }

        public Task<CloudSaveResult> UploadAsync(string slotName, byte[] data, string expectedRevision = null, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (Status == ServiceStatus.Disabled) return Task.FromResult(CloudSaveResult.Failure(ServiceError.Disabled, "Cloud Save is disabled."));
            if (Status != ServiceStatus.Ready) return Task.FromResult(CloudSaveResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            if (string.IsNullOrWhiteSpace(slotName) || data == null) return Task.FromResult(CloudSaveResult.Failure(ServiceError.Configuration, "A slot name and serialized save bytes are required."));
            return UploadExternalAsync(slotName, data, ComputeHash(data), expectedRevision, cancellationToken);
        }

        public Task<CloudLoadResult> DownloadAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (Status == ServiceStatus.Disabled) return Task.FromResult(CloudLoadResult.Failure(ServiceError.Disabled, "Cloud Save is disabled."));
            if (Status != ServiceStatus.Ready) return Task.FromResult(CloudLoadResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            return DownloadExternalAsync(slotName, cancellationToken);
        }

        public Task<CloudSaveResult> DeleteAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (!Capabilities.SupportsDelete) return Task.FromResult(CloudSaveResult.Failure(ServiceError.UnsupportedPlatform, "The selected provider does not support deletion."));
            if (Status != ServiceStatus.Ready) return Task.FromResult(CloudSaveResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            return DeleteExternalAsync(slotName, cancellationToken);
        }

        public virtual Task ShutdownAsync()
        {
            Status = ServiceStatus.Uninitialized;
            return Task.CompletedTask;
        }

        protected abstract Task<CloudSaveResult> UploadExternalAsync(string slotName, byte[] data, string hash, string expectedRevision, CancellationToken cancellationToken);
        protected abstract Task<CloudLoadResult> DownloadExternalAsync(string slotName, CancellationToken cancellationToken);

        protected virtual Task<CloudSaveResult> DeleteExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            return Task.FromResult(CloudSaveResult.Failure(ServiceError.UnsupportedPlatform, "Deletion is not implemented by this provider."));
        }

        protected static string ComputeHash(byte[] data)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                return Convert.ToBase64String(sha256.ComputeHash(data));
            }
        }
    }
}
