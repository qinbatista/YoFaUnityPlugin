using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Advertisements;

namespace YoFaUnityPlugin.YoFaGameServices.Ads.Providers.UnityAds
{
    public sealed class UnityAdsProvider : AdsServiceBase
    {
        public override AdsCapabilities Capabilities { get; } = new AdsCapabilities(true, true, false, false);

        public override async Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServiceResult validation = await base.InitializeAsync(config, cancellationToken);
            if (!validation.Succeeded) return validation;

            string gameId;
            if (!config.ProviderSettings.TryGetValue("gameId", out gameId) || string.IsNullOrWhiteSpace(gameId) || gameId == "UPDATE_ME")
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Configuration, "Unity Ads requires a platform Game ID.");
            }

            if (!Advertisement.isSupported)
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.UnsupportedPlatform, "Unity Ads is not supported on this platform.");
            }

            if (Advertisement.isInitialized)
            {
                Status = ServiceStatus.Ready;
                return ServiceResult.Success();
            }

            TaskCompletionSource<ServiceResult> completion = new TaskCompletionSource<ServiceResult>();
            bool testMode = false;
            string configuredTestMode;
            if (config.ProviderSettings.TryGetValue("testMode", out configuredTestMode)) bool.TryParse(configuredTestMode, out testMode);

            Status = ServiceStatus.Initializing;
            try
            {
                Advertisement.Initialize(gameId, testMode, new InitializationListener(completion));
                ServiceResult result = await WaitForResult(completion.Task, config.InitializationTimeoutMilliseconds, cancellationToken);
                Status = result.Succeeded ? ServiceStatus.Ready : ServiceStatus.Failed;
                return result;
            }
            catch (Exception exception)
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Ads initialization failed: " + exception.Message);
            }
        }

        protected override Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Unity Ads fullscreen submission requires its request ownership context.");
        }

        protected override async Task<AdShowResult> ShowExternalAsync(AdPlacement placement, AdShowRequest request)
        {
            if (placement.Format == AdFormat.Banner || placement.Format == AdFormat.MediumRectangle)
            {
                return AdShowResult.Failure(placement.CanonicalId, ServiceError.UnsupportedPlatform, "One-shot Unity Ads supports rewarded and interstitial formats only.");
            }

            CancellationToken cancellationToken = request.CancellationToken;
            TaskCompletionSource<AdShowResult> completion = new TaskCompletionSource<AdShowResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (CancellationTokenRegistration cancellationRegistration = cancellationToken.Register(() => completion.TrySetResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Cancelled, "Unity Ads show was cancelled."))))
            {
                try
                {
                    if (!cancellationToken.IsCancellationRequested) Advertisement.Load(placement.ProviderPlacementId, new FullScreenListener(placement.CanonicalId, completion, request));
                    return await completion.Task;
                }
                catch (Exception exception)
                {
                    return AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "Unity Ads load failed: " + exception.Message);
                }
            }
        }

        private static async Task<ServiceResult> WaitForResult(Task<ServiceResult> task, int timeoutMilliseconds, CancellationToken cancellationToken)
        {
            Task timeoutTask = Task.Delay(timeoutMilliseconds, cancellationToken);
            if (await Task.WhenAny(task, timeoutTask) == task) return await task;
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "Unity Ads initialization was cancelled.");
            return ServiceResult.Failure(ServiceError.TimedOut, "Unity Ads initialization timed out.");
        }

        private sealed class InitializationListener : IUnityAdsInitializationListener
        {
            private readonly TaskCompletionSource<ServiceResult> _completion;

            public InitializationListener(TaskCompletionSource<ServiceResult> completion)
            {
                _completion = completion;
            }

            public void OnInitializationComplete()
            {
                _completion.TrySetResult(ServiceResult.Success());
            }

            public void OnInitializationFailed(UnityAdsInitializationError error, string message)
            {
                _completion.TrySetResult(ServiceResult.Failure(ServiceError.Unknown, "Unity Ads initialization failed (" + error + "): " + message));
            }
        }

        private sealed class FullScreenListener : IUnityAdsLoadListener, IUnityAdsShowListener
        {
            private readonly string _canonicalPlacementId;
            private readonly TaskCompletionSource<AdShowResult> _completion;
            private readonly AdShowRequest _request;
            private bool _showRequested;

            public FullScreenListener(string canonicalPlacementId, TaskCompletionSource<AdShowResult> completion, AdShowRequest request)
            {
                _canonicalPlacementId = canonicalPlacementId;
                _completion = completion;
                _request = request;
            }

            public void OnUnityAdsAdLoaded(string adUnitId)
            {
                if (_completion.Task.IsCompleted || _showRequested || !_request.TryAcquireNativeOwnership()) return;
                _showRequested = true;
                try
                {
                    Advertisement.Show(adUnitId, new ShowOptions(), this);
                }
                catch (Exception exception)
                {
                    _completion.TrySetResult(AdShowResult.Failure(_canonicalPlacementId, ServiceError.Unknown, "Unity Ads show failed: " + exception.Message));
                }
            }

            public void OnUnityAdsFailedToLoad(string adUnitId, UnityAdsLoadError error, string message)
            {
                if (_showRequested) return;
                _completion.TrySetResult(AdShowResult.Failure(_canonicalPlacementId, ServiceError.Unknown, "Unity Ads load failed (" + error + "): " + message));
            }

            public void OnUnityAdsShowFailure(string adUnitId, UnityAdsShowError error, string message)
            {
                _completion.TrySetResult(AdShowResult.Failure(_canonicalPlacementId, ServiceError.Unknown, "Unity Ads show failed (" + error + "): " + message));
            }

            public void OnUnityAdsShowStart(string adUnitId)
            {
            }

            public void OnUnityAdsShowClick(string adUnitId)
            {
            }

            public void OnUnityAdsShowComplete(string adUnitId, UnityAdsShowCompletionState completionState)
            {
                if (completionState == UnityAdsShowCompletionState.COMPLETED) _completion.TrySetResult(AdShowResult.Shown(_canonicalPlacementId));
                else _completion.TrySetResult(AdShowResult.Skipped(_canonicalPlacementId));
            }
        }
    }

    public sealed class UnityAdsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AdsServices.RegisterProvider(AdsProviderType.UnityAds, () => new UnityAdsProvider());
        }
    }
}
