using System;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.RemoteConfig;

namespace YoFaUnityPlugin
{
    /// <summary>Feature-owned Remote Config controller that initializes and releases its provider around each fetch.</summary>
    public sealed class YoFaGamesRemoteConfigController
    {
        private static readonly YoFaGamesRemoteConfigController _instance = new YoFaGamesRemoteConfigController();
        private bool _isInitialized;
        private bool _isFetching;

        private YoFaGamesRemoteConfigController()
        {
        }

        public static YoFaGamesRemoteConfigController Instance => _instance;
        public bool IsInitialized => _isInitialized;
        public bool IsFetching => _isFetching;
        public RemoteConfigFetchResult Latest { get; private set; } = RemoteConfigFetchResult.Failure(ServiceError.NotInitialized, "Remote Config has not been fetched.");
        public event Action<RemoteConfigFetchResult> FetchCompleted;

        internal async Task<ServiceResult> InitializeProvider()
        {
            if (_isInitialized) return ServiceResult.Success("Remote Config is already initialized.");
            ServiceResult result = await YoFaGameServicesRemoteConfigContributor.InitializeProvider();
            _isInitialized = result.Succeeded;
            return result;
        }

        internal async Task ShutdownProvider()
        {
            _isFetching = false;
            _isInitialized = false;
            Latest = RemoteConfigFetchResult.Failure(ServiceError.NotInitialized, "Remote Config has been shut down.");
            await ReleaseProvider();
        }

        /// <summary>Fetches Unity Remote Config settings with neutral attributes used by Game Overrides.</summary>
        public void Fetch(RemoteConfigFetchContext context = null)
        {
            RunFetch(context ?? RemoteConfigFetchContext.Empty);
        }

        private async void RunFetch(RemoteConfigFetchContext context)
        {
            if (_isFetching)
            {
                PublishFetchCompleted(RemoteConfigFetchResult.Failure(ServiceError.DuplicateOperation, "A Remote Config fetch is already in progress."));
                return;
            }

            _isFetching = true;
            RemoteConfigFetchResult result;
            try
            {
                ServiceResult initializationResult = await InitializeProvider();
                result = initializationResult.Succeeded
                    ? await RemoteConfigServices.Default.FetchAsync(context)
                    : RemoteConfigFetchResult.Failure(initializationResult.Error, initializationResult.Message);
            }
            catch (Exception exception)
            {
                result = RemoteConfigFetchResult.Failure(ServiceError.Unknown, "Remote Config fetch failed: " + exception.Message);
            }

            try
            {
                await ReleaseProvider();
            }
            catch (Exception exception)
            {
                result = RemoteConfigFetchResult.Failure(ServiceError.Unknown, "Remote Config provider release failed: " + exception.Message);
            }
            finally
            {
                _isFetching = false;
            }

            Latest = result;
            PublishFetchCompleted(result);
        }

        private async Task ReleaseProvider()
        {
            _isInitialized = false;
            await RemoteConfigServices.ShutdownAsync();
        }

        private void PublishFetchCompleted(RemoteConfigFetchResult result)
        {
            Action<RemoteConfigFetchResult> listeners = FetchCompleted;
            if (listeners == null) return;
            try { listeners(result); } catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
        }
    }
}
