using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public static class CloudSaveServices
    {
        private static readonly ProviderRegistry<CloudSaveProviderType, ICloudSaveService> Providers = new ProviderRegistry<CloudSaveProviderType, ICloudSaveService>();

        public static ICloudSaveService Default { get; private set; } = new UninitializedCloudSaveService();
        public static CloudSaveProviderType CurrentProviderType { get; private set; } = CloudSaveProviderType.None;

        public static void RegisterProvider(CloudSaveProviderType providerType, Func<ICloudSaveService> factory)
        {
            Providers.Register(providerType, factory);
        }

        public static async Task<ServiceResult> InitializeAsync(IReadOnlyDictionary<ServicePlatform, CloudSaveProviderType> providerByPlatform, IReadOnlyDictionary<ProviderTarget<CloudSaveProviderType>, ProviderSettings> settingsByTarget, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServicePlatform platform = ServicePlatformResolver.Resolve();
            CloudSaveProviderType providerType;
            if (providerByPlatform == null || !providerByPlatform.TryGetValue(platform, out providerType)) return ServiceResult.Failure(ServiceError.Configuration, "No Cloud Save provider is configured for " + platform + ".");

            ProviderTarget<CloudSaveProviderType> target = new ProviderTarget<CloudSaveProviderType>(platform, providerType);
            ProviderSettings settings;
            if (settingsByTarget == null || !settingsByTarget.TryGetValue(target, out settings)) settings = ProviderSettings.Empty;

            ProviderRegistryBootstrap.EnsureRegistered();
            ICloudSaveService provider;
            if (!Providers.TryCreate(providerType, out provider)) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Cloud Save provider " + providerType + " is not compiled for " + platform + ".");

            ServiceResult result = await provider.InitializeAsync(new CloudSaveConfig(platform, providerType, settings), cancellationToken);
            if (!result.Succeeded)
            {
                await provider.ShutdownAsync();
                Default = new UninitializedCloudSaveService();
                CurrentProviderType = CloudSaveProviderType.None;
                return result;
            }

            Default = provider;
            CurrentProviderType = providerType;
            return result;
        }

        public static async Task ShutdownAsync()
        {
            ICloudSaveService provider = Default;
            Default = new UninitializedCloudSaveService();
            CurrentProviderType = CloudSaveProviderType.None;
            await provider.ShutdownAsync();
        }

        private sealed class UninitializedCloudSaveService : ICloudSaveService
        {
            public ServiceStatus Status => ServiceStatus.Uninitialized;
            public CloudSaveCapabilities Capabilities { get; } = new CloudSaveCapabilities(false, false);

            public Task<ServiceResult> InitializeAsync(CloudSaveConfig config, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.NotInitialized, "Use CloudSaveServices.InitializeAsync before syncing saves."));
            }

            public Task<CloudSaveResult> UploadAsync(string slotName, byte[] data, string expectedRevision = null, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(CloudSaveResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            }

            public Task<CloudLoadResult> DownloadAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(CloudLoadResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            }

            public Task<CloudSaveResult> DeleteAsync(string slotName, CancellationToken cancellationToken = default(CancellationToken))
            {
                return Task.FromResult(CloudSaveResult.Failure(ServiceError.NotInitialized, "Cloud Save is not initialized."));
            }

            public Task ShutdownAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
