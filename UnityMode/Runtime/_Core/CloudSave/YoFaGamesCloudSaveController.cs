using System;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.CloudSave;

namespace YoFaUnityPlugin
{
    /// <summary>Feature-owned Cloud Save controller with per-operation provider lifetime and shared-session reuse.</summary>
    public sealed class YoFaGamesCloudSaveController
    {
        private static readonly YoFaGamesCloudSaveController _instance = new YoFaGamesCloudSaveController();
        private readonly SemaphoreSlim _operationGate = new SemaphoreSlim(1, 1);

        private YoFaGamesCloudSaveController()
        {
        }

        public static YoFaGamesCloudSaveController Instance => _instance;
        public event Action<CloudSaveOperationResult> CloudSaveCompleted;

        internal async Task ShutdownProvider()
        {
            await _operationGate.WaitAsync();
            try
            {
                await ReleaseProviderAsync();
            }
            finally
            {
                _operationGate.Release();
            }
        }

        /// <summary>Initializes, uploads game-owned serialized bytes to one player file, and releases the provider before publishing the result.</summary>
        public void Save(string slotId, byte[] data, string expectedRevision = null)
        {
            byte[] payload = data == null ? null : (byte[])data.Clone();
            RunSave(slotId, payload, expectedRevision);
        }

        private async void RunSave(string slotId, byte[] data, string expectedRevision)
        {
            CloudSaveResult result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save upload did not start.");
            bool operationGateAcquired = false;
            try
            {
                await _operationGate.WaitAsync();
                operationGateAcquired = true;
                ServiceResult initialization = await InitializeProviderAsync();
                result = initialization.Succeeded ? await CloudSaveServices.Default.UploadAsync(slotId, data, expectedRevision) : CloudSaveResult.Failure(initialization.Error, initialization.Message);
            }
            catch (Exception exception)
            {
                result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save upload failed: " + exception.Message);
            }
            finally
            {
                if (operationGateAcquired)
                {
                    try
                    {
                        await ReleaseProviderAsync();
                    }
                    catch (Exception exception)
                    {
                        result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save upload cleanup failed: " + exception.Message);
                    }
                    finally
                    {
                        _operationGate.Release();
                    }
                }
            }

            PublishCloudSaveCompleted(CloudSaveOperationResult.FromSave(slotId, result));
        }

        /// <summary>Initializes, restores game-owned serialized bytes from one player file, and releases the provider before publishing the result.</summary>
        // code-gate: semantic-boundary=Public void trigger owns async initialization, provider release, and one completion event.
        public void Load(string slotId)
        {
            RunLoad(slotId);
        }

        private async void RunLoad(string slotId)
        {
            CloudLoadResult result = CloudLoadResult.Failure(ServiceError.Unknown, "Cloud Save download did not start.");
            bool operationGateAcquired = false;
            try
            {
                await _operationGate.WaitAsync();
                operationGateAcquired = true;
                ServiceResult initialization = await InitializeProviderAsync();
                result = initialization.Succeeded ? await CloudSaveServices.Default.DownloadAsync(slotId) : CloudLoadResult.Failure(initialization.Error, initialization.Message);
            }
            catch (Exception exception)
            {
                result = CloudLoadResult.Failure(ServiceError.Unknown, "Cloud Save download failed: " + exception.Message);
            }
            finally
            {
                if (operationGateAcquired)
                {
                    try
                    {
                        await ReleaseProviderAsync();
                    }
                    catch (Exception exception)
                    {
                        result = CloudLoadResult.Failure(ServiceError.Unknown, "Cloud Save download cleanup failed: " + exception.Message);
                    }
                    finally
                    {
                        _operationGate.Release();
                    }
                }
            }

            PublishCloudSaveCompleted(CloudSaveOperationResult.FromLoad(slotId, result));
        }

        /// <summary>Initializes, deletes one player file, and releases the provider before publishing the result.</summary>
        // code-gate: semantic-boundary=Public void trigger owns async initialization, provider release, and one completion event.
        public void Delete(string slotId)
        {
            RunDelete(slotId);
        }

        private async void RunDelete(string slotId)
        {
            CloudSaveResult result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save deletion did not start.");
            bool operationGateAcquired = false;
            try
            {
                await _operationGate.WaitAsync();
                operationGateAcquired = true;
                ServiceResult initialization = await InitializeProviderAsync();
                result = initialization.Succeeded ? await CloudSaveServices.Default.DeleteAsync(slotId) : CloudSaveResult.Failure(initialization.Error, initialization.Message);
            }
            catch (Exception exception)
            {
                result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save deletion failed: " + exception.Message);
            }
            finally
            {
                if (operationGateAcquired)
                {
                    try
                    {
                        await ReleaseProviderAsync();
                    }
                    catch (Exception exception)
                    {
                        result = CloudSaveResult.Failure(ServiceError.Unknown, "Cloud Save deletion cleanup failed: " + exception.Message);
                    }
                    finally
                    {
                        _operationGate.Release();
                    }
                }
            }

            PublishCloudSaveCompleted(CloudSaveOperationResult.FromDelete(slotId, result));
        }

        private static async Task<ServiceResult> InitializeProviderAsync()
        {
            return await YoFaGameServicesCloudSaveContributor.InitializeProvider();
        }

        private static async Task ReleaseProviderAsync()
        {
            await CloudSaveServices.ShutdownAsync();
        }

        private void PublishCloudSaveCompleted(CloudSaveOperationResult result)
        {
            Action<CloudSaveOperationResult> listeners = CloudSaveCompleted;
            if (listeners == null) return;
            try { listeners(result); } catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
        }
    }
}
