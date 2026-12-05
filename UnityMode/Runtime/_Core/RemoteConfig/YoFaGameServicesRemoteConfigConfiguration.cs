using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public sealed class YoFaGameServicesRemoteConfigContributor : IYoFaGameServicesModuleContributor, IYoFaGameServicesSessionParticipant
    {
        public GameServiceModule Module => GameServiceModule.RemoteConfig;
        public bool SupportsInitialization => true;
        public int ShutdownOrder => 30;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return RemoteConfigProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, RemoteConfigProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.RemoteConfig, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            return YoFaGameServicesConfigurationCore.TryGetProviderSelection(providers, CreateSettings(providers), platform, RemoteConfigProviderBuildDefinitions.Get, out selection);
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            return TryGetBuildSelection(platform, out selection) ? ServiceResult.Success() : ServiceResult.Failure(ServiceError.Configuration, "Remote Config has an unknown or missing provider for " + platform + ".");
        }

        public async Task<ServiceResult> InitializeAsync()
        {
            return await YoFaGamesRemoteConfigController.Instance.InitializeProvider();
        }

        public async Task ShutdownAsync()
        {
            await YoFaGamesRemoteConfigController.Instance.ShutdownProvider();
        }

        internal static Task<ServiceResult> InitializeProvider()
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            if (RemoteConfigServices.Default.Status == ServiceStatus.Ready) return Task.FromResult(ServiceResult.Success());
            IReadOnlyDictionary<ServicePlatform, RemoteConfigProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.RemoteConfig, out providers, out error)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, error));
            return RemoteConfigServices.InitializeAsync(providers, CreateSettings(providers), CancellationToken.None);
        }

        private static IReadOnlyDictionary<ProviderTarget<RemoteConfigProviderType>, ProviderSettings> CreateSettings(IReadOnlyDictionary<ServicePlatform, RemoteConfigProviderType> providers)
        {
            Dictionary<ProviderTarget<RemoteConfigProviderType>, ProviderSettings> settings = new Dictionary<ProviderTarget<RemoteConfigProviderType>, ProviderSettings>();
            foreach (YoFaGameServicesPlatformConfiguration platform in YoFaGameServicesProjectConfiguration.LoadRequired().Platforms)
            {
                RemoteConfigProviderType providerType;
                if (!providers.TryGetValue(platform.Platform, out providerType) || string.IsNullOrWhiteSpace(platform.RemoteConfigEnvironmentId)) continue;
                settings[new ProviderTarget<RemoteConfigProviderType>(platform.Platform, providerType)] = ProviderSettings.From(new KeyValuePair<string, string>("environmentId", platform.RemoteConfigEnvironmentId));
            }

            return settings;
        }
    }
}
