using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public abstract class AdsServiceBase : IAdsService
    {
        private readonly Dictionary<string, TaskCompletionSource<bool>> _placementsInFlight = new Dictionary<string, TaskCompletionSource<bool>>(StringComparer.Ordinal);
        private AdsConfig _config;
        private CancellationTokenSource _shutdownCancellation;
        private Task _shutdownTask = Task.CompletedTask;

        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;
        public virtual AdsCapabilities Capabilities { get; } = new AdsCapabilities(false, false, false, false);

        public virtual Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(ServiceResult.Failure(ServiceError.Cancelled, "Ads initialization was cancelled."));
            if (config == null) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Ads configuration is required."));
            if (config.ShowTimeoutMilliseconds <= 0) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Ads show timeout must be positive."));
            if (_shutdownCancellation != null) return Task.FromResult(ServiceResult.Failure(ServiceError.DuplicateOperation, "Release the current Ads provider before initializing it again."));

            _config = config;
            _shutdownCancellation = new CancellationTokenSource();
            Status = ServiceStatus.Ready;
            return Task.FromResult(ServiceResult.Success());
        }

        public async Task<AdShowResult> ShowAsync(string canonicalPlacementId, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (Status == ServiceStatus.Disabled) return AdShowResult.Failure(canonicalPlacementId, ServiceError.Disabled, "Ads are disabled.");
            if (Status != ServiceStatus.Ready) return AdShowResult.Failure(canonicalPlacementId, ServiceError.NotInitialized, "Ads are not initialized.");
            if (cancellationToken.IsCancellationRequested) return AdShowResult.Failure(canonicalPlacementId, ServiceError.Cancelled, "Ad show was cancelled.");

            AdPlacement placement;
            if (!_config.TryResolvePlacement(canonicalPlacementId, out placement)) return AdShowResult.Failure(canonicalPlacementId, ServiceError.Configuration, "No valid provider placement ID is configured for " + canonicalPlacementId + " on " + _config.Platform + ".");
            if (placement.Format == AdFormat.Banner || placement.Format == AdFormat.MediumRectangle) return AdShowResult.Failure(canonicalPlacementId, ServiceError.UnsupportedPlatform, "One-shot Ads Show supports rewarded and interstitial ads only; persistent Banner and MREC formats require a separate lifecycle.");

            TaskCompletionSource<bool> settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_placementsInFlight)
            {
                if (_placementsInFlight.ContainsKey(canonicalPlacementId)) return AdShowResult.Failure(canonicalPlacementId, ServiceError.DuplicateOperation, "An ad is already being shown for " + canonicalPlacementId + ".");
                _placementsInFlight.Add(canonicalPlacementId, settled);
            }

            try
            {
                using (AdShowRequest request = new AdShowRequest(_config.ShowTimeoutMilliseconds, cancellationToken, _shutdownCancellation.Token))
                {
                    AdShowResult result;
                    try
                    {
                        result = await ShowExternalAsync(placement, request);
                    }
                    catch (OperationCanceledException)
                    {
                        result = AdShowResult.Failure(canonicalPlacementId, ServiceError.Cancelled, "Ad show was cancelled.");
                    }

                    if (request.HasNativeOwnership)
                    {
                        if (cancellationToken.IsCancellationRequested || _shutdownCancellation.IsCancellationRequested) return AdShowResult.Failure(canonicalPlacementId, ServiceError.Cancelled, "Ad show was cancelled after native completion.");
                        return result;
                    }

                    if (result.Succeeded || !request.CancellationToken.IsCancellationRequested) return result;
                    if (cancellationToken.IsCancellationRequested || _shutdownCancellation.IsCancellationRequested) return AdShowResult.Failure(canonicalPlacementId, ServiceError.Cancelled, "Ad show was cancelled.");
                    if (result.State == AdShowState.Skipped) return result;
                    return AdShowResult.Failure(canonicalPlacementId, ServiceError.TimedOut, "Ad show timed out.");
                }
            }
            finally
            {
                lock (_placementsInFlight) _placementsInFlight.Remove(canonicalPlacementId);
                settled.TrySetResult(true);
            }
        }

        public virtual Task ShutdownAsync()
        {
            if (!_shutdownTask.IsCompleted) return _shutdownTask;
            _shutdownTask = ShutdownOperationsAsync();
            return _shutdownTask;
        }

        private async Task ShutdownOperationsAsync()
        {
            Status = ServiceStatus.Uninitialized;
            if (_shutdownCancellation == null) return;
            _shutdownCancellation.Cancel();
            List<Task> operations = new List<Task>();
            lock (_placementsInFlight)
            {
                foreach (TaskCompletionSource<bool> operation in _placementsInFlight.Values) operations.Add(operation.Task);
            }
            await Task.WhenAll(operations);
            _shutdownCancellation.Dispose();
            _shutdownCancellation = null;
        }

        protected abstract Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken);

        protected virtual Task<AdShowResult> ShowExternalAsync(AdPlacement placement, AdShowRequest request) => ShowExternalAsync(placement, request.CancellationToken);
    }
}
