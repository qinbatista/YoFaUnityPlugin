using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    /// <summary>One protected Unity-provider session lease. Dispose it after the IAP, Cloud Save, or Remote Config operation finishes.</summary>
    public sealed class YoFaGamesUnityProviderSessionLease : IDisposable
    {
        private bool _released;

        internal YoFaGamesUnityProviderSessionLease(ServiceResult result, string userId)
        {
            Result = result;
            UserId = userId ?? "";
        }

        public ServiceResult Result { get; }
        public string UserId { get; }
        public bool IsAuthorized => Result.Succeeded;

        public void Dispose()
        {
            if (_released) return;

            _released = true;
            if (IsAuthorized) YoFaGamesUnityProviderSession.ReleaseSessionLease();
        }
    }

}
