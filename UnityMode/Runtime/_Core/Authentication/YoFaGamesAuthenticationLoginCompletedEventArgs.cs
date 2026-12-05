using System;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    /// <summary>One provider-neutral Authentication login completion payload.</summary>
    public sealed class YoFaGamesAuthenticationLoginCompletedEventArgs : EventArgs
    {
        public YoFaGamesAuthenticationLoginCompletedEventArgs(AuthenticationProviderType providerType, ServiceResult result)
            : this(providerType, result, YoFaGamesAuthenticationLoginIntent.PreserveCurrentPlayer)
        {
        }

        public YoFaGamesAuthenticationLoginCompletedEventArgs(AuthenticationProviderType providerType, ServiceResult result, YoFaGamesAuthenticationLoginIntent intent, int? providerErrorCode = null)
            : this(providerType, result, intent, providerErrorCode, AuthenticationLoginStage.Unspecified)
        {
        }

        public YoFaGamesAuthenticationLoginCompletedEventArgs(AuthenticationProviderType providerType, ServiceResult result, YoFaGamesAuthenticationLoginIntent intent, int? providerErrorCode, AuthenticationLoginStage providerStage)
        {
            ProviderStage = providerStage;
            ProviderType = providerType;
            Result = result;
            Intent = intent;
            ProviderErrorCode = providerErrorCode;
        }

        public AuthenticationProviderType ProviderType { get; }
        public ServiceResult Result { get; }
        public YoFaGamesAuthenticationLoginIntent Intent { get; }
        /// <summary>The exact structured provider code when supplied; NotFound alone does not attest an unlinked account.</summary>
        public int? ProviderErrorCode { get; }
        public AuthenticationLoginStage ProviderStage { get; }
    }
}
