using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.RemoteConfig;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig.Providers.UnityRemoteConfig
{
    public sealed class UnityRemoteConfigProvider : RemoteConfigServiceBase
    {
        public override async Task<ServiceResult> InitializeAsync(RemoteConfigConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServiceResult validation = await base.InitializeAsync(config, cancellationToken);
            if (!validation.Succeeded) return validation;

            Status = ServiceStatus.Initializing;
            ServiceResult runtime = await YoFaGamesUnityProviderRuntime.InitializeAsync();
            if (!runtime.Succeeded)
            {
                Status = ServiceStatus.Failed;
                return runtime;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                Status = ServiceStatus.Uninitialized;
                return ServiceResult.Failure(ServiceError.Cancelled, "Unity Remote Config initialization was cancelled.");
            }

            string environmentId;
            if (config.ProviderSettings.TryGetValue("environmentId", out environmentId) && !string.IsNullOrWhiteSpace(environmentId) && environmentId != "UPDATE_ME") RemoteConfigService.Instance.SetEnvironmentID(environmentId);
            Status = ServiceStatus.Ready;
            return ServiceResult.Success();
        }

        protected override async Task<RemoteConfigFetchResult> FetchExternalAsync(RemoteConfigFetchContext context, CancellationToken cancellationToken)
        {
            YoFaGamesUnityProviderSessionLease sessionLease = await YoFaGamesUnityProviderSession.AcquireSessionLeaseAsync(cancellationToken);
            if (!sessionLease.IsAuthorized) return RemoteConfigFetchResult.Failure(sessionLease.Result.Error, sessionLease.Result.Message);

            try
            {
                RemoteConfigService.Instance.SetCustomUserID(sessionLease.UserId);
                RuntimeConfig runtimeConfig = await RemoteConfigService.Instance.FetchConfigsAsync(context.CopyUserAttributes(), context.CopyAppAttributes());
                if (cancellationToken.IsCancellationRequested) return RemoteConfigFetchResult.Failure(ServiceError.Cancelled, "Unity Remote Config fetch was cancelled.");

                RemoteConfigOrigin origin = ResolveOrigin(runtimeConfig.origin);
                if (origin == RemoteConfigOrigin.Default) return RemoteConfigFetchResult.Failure(ServiceError.ProviderUnavailable, "Unity Remote Config returned only local defaults; no remote or cached configuration was available.");

                Dictionary<string, RemoteConfigValue> values = new Dictionary<string, RemoteConfigValue>(StringComparer.Ordinal);
                foreach (string key in runtimeConfig.GetKeys()) values[key] = new RemoteConfigValue(runtimeConfig.GetString(key, ""), runtimeConfig.GetJson(key, ""));
                string message = origin == RemoteConfigOrigin.Remote ? "Unity Remote Config returned live settings." : "Unity Remote Config returned cached settings.";
                return RemoteConfigFetchResult.Success(origin, runtimeConfig.environmentId, runtimeConfig.assignmentId, runtimeConfig.configAssignmentHash, values, message);
            }
            catch (Exception exception)
            {
                return RemoteConfigFetchResult.Failure(ServiceError.Unknown, "Unity Remote Config fetch failed: " + exception.Message);
            }
            finally
            {
                sessionLease.Dispose();
            }
        }

        private static RemoteConfigOrigin ResolveOrigin(ConfigOrigin origin)
        {
            switch (origin)
            {
                case ConfigOrigin.Remote:
                    return RemoteConfigOrigin.Remote;
                case ConfigOrigin.Cached:
                    return RemoteConfigOrigin.Cached;
                default:
                    return RemoteConfigOrigin.Default;
            }
        }
    }

    public sealed class UnityRemoteConfigProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            RemoteConfigServices.RegisterProvider(RemoteConfigProviderType.UnityRemoteConfig, () => new UnityRemoteConfigProvider());
        }
    }
}
