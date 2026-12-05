using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    /// <summary>Provider-only cold platform sign-in ownership; release waits until the actual sign-in and verification settle.</summary>
    public sealed class YoFaGamesUnityProviderRecoveryReservation
    {
        private TaskCompletionSource<bool> _settled = CreateCompletedSignal();

        internal YoFaGamesUnityProviderRecoveryReservation(ServiceResult result) { Result = result; }

        public ServiceResult Result { get; }
        public bool IsReserved => Result.Succeeded;
        public int? ProviderErrorCode { get; private set; }
        internal bool RecoveryStarted { get; private set; }
        internal Task RecoverySettled => _settled.Task;

        internal void BeginRecovery()
        {
            RecoveryStarted = true;
            _settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        internal void CompleteRecovery(int? providerErrorCode)
        {
            ProviderErrorCode = providerErrorCode;
            _settled.TrySetResult(true);
        }

        public Task ReleaseAsync() => YoFaGamesUnityProviderSession.ReleaseRecoveryReservationAsync(this);

        private static TaskCompletionSource<bool> CreateCompletedSignal()
        {
            TaskCompletionSource<bool> signal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            signal.TrySetResult(true);
            return signal;
        }
    }

}
