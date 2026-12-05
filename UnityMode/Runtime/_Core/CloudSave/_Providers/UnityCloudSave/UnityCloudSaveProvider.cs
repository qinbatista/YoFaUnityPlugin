using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Internal;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave.Providers.UnityCloudSave
{
    /// <summary>
    /// Unity Cloud Save Player Files adapter. It accepts game-owned serialized bytes only;
    /// the provider owns Unity Services initialization and anonymous authentication.
    /// </summary>
    public sealed class UnityCloudSaveProvider : CloudSaveServiceBase
    {
        public override CloudSaveCapabilities Capabilities { get; } = new CloudSaveCapabilities(true, true);

        public override async Task<ServiceResult> InitializeAsync(CloudSaveConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServiceResult validation = await base.InitializeAsync(config, cancellationToken);
            if (!validation.Succeeded) return validation;

            Status = ServiceStatus.Initializing;
            try
            {
                ServiceResult runtime = await YoFaGamesUnityProviderRuntime.InitializeAsync();
                if (!runtime.Succeeded) return runtime;
                if (cancellationToken.IsCancellationRequested)
                {
                    Status = ServiceStatus.Uninitialized;
                    return ServiceResult.Failure(ServiceError.Cancelled, "Unity Cloud Save initialization was cancelled.");
                }

                Status = ServiceStatus.Ready;
                return ServiceResult.Success();
            }
            catch (Exception exception)
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Cloud Save initialization failed: " + exception.Message);
            }
        }

        protected override async Task<CloudSaveResult> UploadExternalAsync(string slotName, byte[] data, string hash, string expectedRevision, CancellationToken cancellationToken)
        {
            YoFaGamesUnityProviderSessionLease sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync(cancellationToken);
            if (!sessionLease.IsAuthorized) return CloudSaveResult.Failure(sessionLease.Result.Error, sessionLease.Result.Message);

            try
            {
                return await UploadCurrentFileAsync(CloudSaveService.Instance.Files.Player, slotName, data, hash, expectedRevision, cancellationToken);
            }
            catch (CloudSaveConflictException exception)
            {
                return CloudSaveResult.Failure(ServiceError.Pending, "Unity Cloud Save revision conflict for " + slotName + ": " + exception.Message);
            }
            catch (Exception exception)
            {
                return CreateUploadFailure(slotName, exception);
            }
            finally
            {
                sessionLease.Dispose();
            }
        }

        private static CloudSaveResult CreateUploadFailure(string slotName, Exception exception)
        {
            CloudSaveException cloudSaveException = exception as CloudSaveException;
            bool conflict = cloudSaveException != null && cloudSaveException.Reason == CloudSaveExceptionReason.Conflict;
            ServiceError error = conflict ? ServiceError.Pending : ServiceError.Unknown;
            string message = conflict ? "Unity Cloud Save revision conflict for " : "Unity Cloud Save upload failed for ";
            return CloudSaveResult.Failure(error, message + slotName + ": " + exception.Message);
        }

        protected override async Task<CloudLoadResult> DownloadExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            YoFaGamesUnityProviderSessionLease sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync(cancellationToken);
            if (!sessionLease.IsAuthorized) return CloudLoadResult.Failure(sessionLease.Result.Error, sessionLease.Result.Message);

            try
            {
                return await ReadCurrentFileAsync(CloudSaveService.Instance.Files.Player, slotName, cancellationToken);
            }
            catch (Exception exception)
            {
                return CreateDownloadFailure(slotName, exception);
            }
            finally
            {
                sessionLease.Dispose();
            }
        }

        private static async Task<CloudSaveResult> UploadCurrentFileAsync(IPlayerFilesService files, string slotName, byte[] data, string hash, string expectedRevision, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return CloudSaveResult.Failure(ServiceError.Cancelled, "Unity Cloud Save upload was cancelled.");
            SaveOptions options = string.IsNullOrWhiteSpace(expectedRevision) ? null : new SaveOptions { WriteLock = expectedRevision };
            await files.SaveAsync(slotName, data, options);
            CloudLoadResult readback = await ReadCurrentFileAsync(files, slotName, cancellationToken);
            if (!readback.Succeeded) return CloudSaveResult.Failure(readback.Error, readback.Message);
            if (!string.Equals(readback.Metadata.Hash, hash, StringComparison.Ordinal)) return CloudSaveResult.Failure(ServiceError.Pending, "Unity Cloud Save changed after upload for " + slotName + "; the current file was preserved.");
            return CloudSaveResult.Success(readback.Metadata);
        }

        private static async Task<CloudLoadResult> ReadCurrentFileAsync(IPlayerFilesService files, string slotName, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return CloudLoadResult.Failure(ServiceError.Cancelled, "Unity Cloud Save download was cancelled.");
            Unity.Services.CloudSave.Models.FileItem before = await files.GetMetadataAsync(slotName);
            if (cancellationToken.IsCancellationRequested) return CloudLoadResult.Failure(ServiceError.Cancelled, "Unity Cloud Save download was cancelled.");
            if (before == null || string.IsNullOrWhiteSpace(before.WriteLock)) return CloudLoadResult.Failure(ServiceError.Pending, "Unity Cloud Save returned no write lock for " + slotName + "; the current file was preserved.");
            byte[] data = await files.LoadBytesAsync(slotName);
            if (cancellationToken.IsCancellationRequested) return CloudLoadResult.Failure(ServiceError.Cancelled, "Unity Cloud Save download was cancelled.");
            Unity.Services.CloudSave.Models.FileItem after = await files.GetMetadataAsync(slotName);
            if (cancellationToken.IsCancellationRequested) return CloudLoadResult.Failure(ServiceError.Cancelled, "Unity Cloud Save download was cancelled.");
            // The SDK downloads bytes and metadata separately. A newer lock must never
            // authorize writing a snapshot downloaded before another device's update.
            if (after == null || data == null || !string.Equals(before.WriteLock, after.WriteLock, StringComparison.Ordinal) || before.Size != after.Size || after.Size != data.LongLength) return CloudLoadResult.Failure(ServiceError.Pending, "Unity Cloud Save changed while downloading " + slotName + "; retry from the current file.");
            return CloudLoadResult.Success(data, new CloudSaveMetadata(ComputeHash(data), after.WriteLock));
        }

        private static CloudLoadResult CreateDownloadFailure(string slotName, Exception exception)
        {
            CloudSaveException cloudSaveException = exception as CloudSaveException;
            ServiceError error = cloudSaveException != null && cloudSaveException.Reason == CloudSaveExceptionReason.NotFound
                ? ServiceError.NotFound
                : ServiceError.Unknown;
            return CloudLoadResult.Failure(error, "Unity Cloud Save download failed for " + slotName + ": " + exception.Message);
        }

        protected override async Task<CloudSaveResult> DeleteExternalAsync(string slotName, CancellationToken cancellationToken)
        {
            YoFaGamesUnityProviderSessionLease sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync(cancellationToken);
            if (!sessionLease.IsAuthorized) return CloudSaveResult.Failure(sessionLease.Result.Error, sessionLease.Result.Message);

            try
            {
                await CloudSaveService.Instance.Files.Player.DeleteAsync(slotName);
                if (cancellationToken.IsCancellationRequested) return CloudSaveResult.Failure(ServiceError.Cancelled, "Unity Cloud Save deletion was cancelled.");
                return CloudSaveResult.Success(new CloudSaveMetadata("", ""));
            }
            catch (CloudSaveConflictException exception)
            {
                return CloudSaveResult.Failure(ServiceError.Pending, "Unity Cloud Save revision conflict while deleting " + slotName + ": " + exception.Message);
            }
            catch (Exception exception)
            {
                return CloudSaveResult.Failure(ServiceError.Unknown, "Unity Cloud Save deletion failed for " + slotName + ": " + exception.Message);
            }
            finally
            {
                sessionLease.Dispose();
            }
        }

    }

    public sealed class UnityCloudSaveProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CloudSaveServices.RegisterProvider(CloudSaveProviderType.UnityCloudSave, () => new UnityCloudSaveProvider());
        }
    }
}
