using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public abstract class RemoteConfigServiceBase : IRemoteConfigService
    {
        protected RemoteConfigConfig Config { get; private set; }
        public ServiceStatus Status { get; protected set; } = ServiceStatus.Uninitialized;

        public virtual Task<ServiceResult> InitializeAsync(RemoteConfigConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(ServiceResult.Failure(ServiceError.Cancelled, "Remote Config initialization was cancelled."));
            if (config == null) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Remote Config configuration is required."));

            Config = config;
            Status = ServiceStatus.Ready;
            return Task.FromResult(ServiceResult.Success());
        }

        public Task<RemoteConfigFetchResult> FetchAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (Status == ServiceStatus.Disabled) return Task.FromResult(RemoteConfigFetchResult.Failure(ServiceError.Disabled, "Remote Config is disabled."));
            if (Status != ServiceStatus.Ready) return Task.FromResult(RemoteConfigFetchResult.Failure(ServiceError.NotInitialized, "Remote Config is not initialized."));
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(RemoteConfigFetchResult.Failure(ServiceError.Cancelled, "Remote Config fetch was cancelled."));
            return FetchExternalAsync(context ?? RemoteConfigFetchContext.Empty, cancellationToken);
        }

        public virtual Task ShutdownAsync()
        {
            Config = null;
            Status = ServiceStatus.Uninitialized;
            return Task.CompletedTask;
        }

        protected abstract Task<RemoteConfigFetchResult> FetchExternalAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken);
    }
}
