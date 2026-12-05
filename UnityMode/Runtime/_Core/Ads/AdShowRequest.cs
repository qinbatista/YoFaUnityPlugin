using System;
using System.Threading;

namespace YoFaUnityPlugin.YoFaGameServices.Ads
{
    /// <summary>Owns one waiting deadline; native fullscreen submission retains the operation until its real terminal callback.</summary>
    public sealed class AdShowRequest : IDisposable
    {
        private readonly object _gate = new object();
        private readonly CancellationTokenSource _waitingCancellation = new CancellationTokenSource();
        private readonly CancellationToken _waitingToken;
        private readonly CancellationToken _callerCancellation;
        private readonly CancellationToken _shutdownCancellation;
        private CancellationTokenRegistration _callerRegistration;
        private CancellationTokenRegistration _shutdownRegistration;
        private Timer _deadline;
        private bool _nativeOwned;
        private bool _waitingEnded;
        private bool _disposed;

        public AdShowRequest(int waitingTimeoutMilliseconds, CancellationToken callerCancellation, CancellationToken shutdownCancellation)
        {
            if (waitingTimeoutMilliseconds <= 0) throw new ArgumentOutOfRangeException(nameof(waitingTimeoutMilliseconds));
            _waitingToken = _waitingCancellation.Token;
            _callerCancellation = callerCancellation;
            _shutdownCancellation = shutdownCancellation;
            _callerRegistration = callerCancellation.Register(EndWaiting);
            _shutdownRegistration = shutdownCancellation.Register(EndWaiting);
            lock (_gate)
            {
                if (!_waitingEnded) _deadline = new Timer(DeadlineElapsed, null, waitingTimeoutMilliseconds, Timeout.Infinite);
            }
        }

        public CancellationToken CancellationToken => _waitingToken;

        public bool HasNativeOwnership
        {
            get { lock (_gate) return _nativeOwned; }
        }

        public bool TryAcquireNativeOwnership()
        {
            lock (_gate)
            {
                if (_disposed || _waitingEnded || _nativeOwned) return false;
                if (_callerCancellation.IsCancellationRequested || _shutdownCancellation.IsCancellationRequested)
                {
                    EndWaiting();
                    return false;
                }

                _nativeOwned = true;
                _deadline?.Change(Timeout.Infinite, Timeout.Infinite);
                return true;
            }
        }

        private void DeadlineElapsed(object state) => EndWaiting();

        private void EndWaiting()
        {
            lock (_gate)
            {
                if (_disposed || _waitingEnded || _nativeOwned) return;
                _waitingEnded = true;
                // Provider cancellation completes only its asynchronous waiter; it never invokes native Show or native cancellation.
                _waitingCancellation.Cancel();
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                EndWaiting();
                _disposed = true;
                _deadline?.Dispose();
                _deadline = null;
            }

            // Disposing a registration may wait for its callback, so it must happen outside the callback's gate.
            _callerRegistration.Dispose();
            _shutdownRegistration.Dispose();
            lock (_gate) _waitingCancellation.Dispose();
        }
    }
}
