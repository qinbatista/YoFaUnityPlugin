using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    public enum AdFormat
    {
        Rewarded,
        Interstitial,
        Banner,
        MediumRectangle
    }

    public enum AdShowState
    {
        Shown,
        Skipped,
        Failed
    }

    public sealed class AdPlacement
    {
        public string CanonicalId { get; }
        public string ProviderPlacementId { get; }
        public AdFormat Format { get; }

        public AdPlacement(string canonicalId, string providerPlacementId, AdFormat format)
        {
            CanonicalId = canonicalId;
            ProviderPlacementId = providerPlacementId;
            Format = format;
        }
    }

    public sealed class AdShowResult
    {
        public bool Succeeded { get; }
        public AdShowState State { get; }
        public string PlacementId { get; }
        public ServiceError Error { get; }
        public string Message { get; }

        private AdShowResult(bool succeeded, AdShowState state, string placementId, ServiceError error, string message)
        {
            Succeeded = succeeded;
            State = state;
            PlacementId = placementId;
            Error = error;
            Message = message;
        }

        public static AdShowResult Shown(string placementId)
        {
            return new AdShowResult(true, AdShowState.Shown, placementId, ServiceError.None, "");
        }

        public static AdShowResult Skipped(string placementId)
        {
            return new AdShowResult(false, AdShowState.Skipped, placementId, ServiceError.None, "Ad was skipped.");
        }

        public static AdShowResult Failure(string placementId, ServiceError error, string message)
        {
            return new AdShowResult(false, AdShowState.Failed, placementId, error, message);
        }
    }

    /// <summary>Settles a rewarded operation once after both independent provider callbacks, or its owner's deadline/cancellation.</summary>
    public sealed class RewardedAdCompletion
    {
        private readonly object _gate = new object();
        private readonly string _placementId;
        private readonly TaskCompletionSource<AdShowResult> _completion = new TaskCompletionSource<AdShowResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _rewarded;
        private bool _closed;

        public RewardedAdCompletion(string placementId)
        {
            _placementId = placementId;
        }

        public Task<AdShowResult> Task => _completion.Task;

        public void Reward()
        {
            lock (_gate)
            {
                _rewarded = true;
                if (_closed) _completion.TrySetResult(AdShowResult.Shown(_placementId));
            }
        }

        public void Close()
        {
            lock (_gate)
            {
                _closed = true;
                if (_rewarded) _completion.TrySetResult(AdShowResult.Shown(_placementId));
            }
        }

        public void Fail(ServiceError error, string message)
        {
            lock (_gate) _completion.TrySetResult(AdShowResult.Failure(_placementId, error, message));
        }

        public void Cancel()
        {
            lock (_gate) _completion.TrySetResult(_closed && !_rewarded ? AdShowResult.Skipped(_placementId) : AdShowResult.Failure(_placementId, ServiceError.Cancelled, "Rewarded ad was cancelled."));
        }
    }
}
