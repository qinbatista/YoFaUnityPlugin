using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    /// <summary>The Unity identity that owns the shared Unity Authentication session.</summary>
    public enum YoFaGamesUnityProviderIdentity
    {
        None,
        Anonymous,
        UnityAuthentication,
        AppleGameCenter,
        GooglePlayGames
    }

}
