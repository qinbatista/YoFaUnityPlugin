using System;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Multiplayer.Connection
{
    public abstract class ConnectionServiceBase : IConnectionService
    {
        public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
        public event Action<ConnectionState> StateChanged;

        public abstract Task<ServiceResult> ConnectAsync(CancellationToken cancellationToken = default(CancellationToken));
        public abstract Task<ServiceResult> DisconnectAsync();
        public abstract Task<ServiceResult> ReconnectAsync(CancellationToken cancellationToken = default(CancellationToken));

        protected void SetState(ConnectionState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(State);
        }
    }
}
