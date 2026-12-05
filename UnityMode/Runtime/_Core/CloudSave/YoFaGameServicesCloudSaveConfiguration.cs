using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public sealed class YoFaGameServicesCloudSaveContributor : IYoFaGameServicesModuleContributor, IYoFaGameServicesSessionParticipant
    {
        public GameServiceModule Module => GameServiceModule.CloudSave;
        public bool SupportsInitialization => false;
        public int ShutdownOrder => 10;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return CloudSaveProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, CloudSaveProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.CloudSave, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            return YoFaGameServicesConfigurationCore.TryGetProviderSelection(providers, CreateSettings(providers), platform, CloudSaveProviderBuildDefinitions.Get, out selection);
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            if (!TryGetBuildSelection(platform, out selection)) return ServiceResult.Failure(ServiceError.Configuration, "Cloud Save has an unknown or missing provider for " + platform + ".");
            if (selection.Definition.ProviderName == CloudSaveProviderType.AppleCloud.ToString()) return selection.Settings.ValidateRequired("containerIdentifier");
            if (selection.Definition.ProviderName == CloudSaveProviderType.SteamCloud.ToString()) return selection.Settings.ValidateRequired("appId");
            return ServiceResult.Success();
        }

        public Task<ServiceResult> InitializeAsync()
        {
            return Task.FromResult(ServiceResult.Failure(ServiceError.Disabled, "Cloud Save initializes per operation."));
        }

        public async Task ShutdownAsync()
        {
            await YoFaGamesCloudSaveController.Instance.ShutdownProvider();
        }

        internal static Task<ServiceResult> InitializeProvider()
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            if (CloudSaveServices.Default.Status == ServiceStatus.Ready) return Task.FromResult(ServiceResult.Success());
            IReadOnlyDictionary<ServicePlatform, CloudSaveProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.CloudSave, out providers, out error)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, error));
            return CloudSaveServices.InitializeAsync(providers, CreateSettings(providers), CancellationToken.None);
        }

        private static IReadOnlyDictionary<ProviderTarget<CloudSaveProviderType>, ProviderSettings> CreateSettings(IReadOnlyDictionary<ServicePlatform, CloudSaveProviderType> providers)
        {
            Dictionary<ProviderTarget<CloudSaveProviderType>, ProviderSettings> settings = new Dictionary<ProviderTarget<CloudSaveProviderType>, ProviderSettings>();
            foreach (YoFaGameServicesPlatformConfiguration platform in YoFaGameServicesProjectConfiguration.LoadRequired().Platforms)
            {
                CloudSaveProviderType providerType;
                if (!providers.TryGetValue(platform.Platform, out providerType) || string.IsNullOrWhiteSpace(platform.CloudSaveEnvironment)) continue;
                settings[new ProviderTarget<CloudSaveProviderType>(platform.Platform, providerType)] = ProviderSettings.From(new KeyValuePair<string, string>("environment", platform.CloudSaveEnvironment));
            }

            return settings;
        }
    }
}
