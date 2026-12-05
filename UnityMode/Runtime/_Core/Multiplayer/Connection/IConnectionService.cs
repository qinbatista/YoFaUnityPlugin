using System;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Multiplayer.Connection
{
    /// <summary>
    /// Neutral connection and heartbeat surface. Providers may be Relay, Steam Networking, Photon, WebSocket, or another backend.
    /// </summary>
    public interface IConnectionService
    {
        ConnectionState State { get; }
        event Action<ConnectionState> StateChanged;
        Task<ServiceResult> ConnectAsync(CancellationToken cancellationToken = default(CancellationToken));
        Task<ServiceResult> DisconnectAsync();
        Task<ServiceResult> ReconnectAsync(CancellationToken cancellationToken = default(CancellationToken));
    }
}
