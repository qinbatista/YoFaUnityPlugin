using System.Collections.Generic;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    public sealed class YoFaGameServicesAuthenticationContributor : IYoFaGameServicesModuleContributor
    {
        public GameServiceModule Module => GameServiceModule.Authentication;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return AuthenticationProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, AuthenticationProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.Authentication, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            AuthenticationProviderType providerType;
            if (!providers.TryGetValue(platform, out providerType))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            if (YoFaGameServicesConfigurationCore.IsAppleCloudServicesSimulatorProfile(platform)) providerType = AuthenticationProviderType.UnityAuthentication;
            IReadOnlyDictionary<ProviderTarget<AuthenticationProviderType>, ProviderSettings> settingsByTarget = CreateSettings(providers);
            ProviderSettings settings;
            if (!settingsByTarget.TryGetValue(new ProviderTarget<AuthenticationProviderType>(platform, providerType), out settings)) settings = ProviderSettings.Empty;
            selection = new ProviderBuildSelection(AuthenticationProviderBuildDefinitions.Get(providerType), settings);
            return true;
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            if (!TryGetBuildSelection(platform, out selection)) return ServiceResult.Failure(ServiceError.Configuration, "Authentication has an unknown or missing provider for " + platform + ".");
            if (selection.Definition.ProviderName == AuthenticationProviderType.GooglePlayGames.ToString()) return selection.Settings.ValidateRequired("clientId");
            if (selection.Definition.ProviderName == AuthenticationProviderType.Steam.ToString()) return selection.Settings.ValidateRequired("appId");
            return ServiceResult.Success();
        }

        private static IReadOnlyDictionary<ProviderTarget<AuthenticationProviderType>, ProviderSettings> CreateSettings(IReadOnlyDictionary<ServicePlatform, AuthenticationProviderType> providers)
        {
            Dictionary<ProviderTarget<AuthenticationProviderType>, ProviderSettings> settings = new Dictionary<ProviderTarget<AuthenticationProviderType>, ProviderSettings>();
            foreach (YoFaGameServicesPlatformConfiguration platform in YoFaGameServicesProjectConfiguration.LoadRequired().Platforms)
            {
                AuthenticationProviderType providerType;
                if (!providers.TryGetValue(platform.Platform, out providerType) || string.IsNullOrWhiteSpace(platform.AuthenticationClientId)) continue;
                string key = providerType == AuthenticationProviderType.Steam ? "appId" : "clientId";
                settings[new ProviderTarget<AuthenticationProviderType>(platform.Platform, providerType)] = ProviderSettings.From(new KeyValuePair<string, string>(key, platform.AuthenticationClientId));
            }

            return settings;
        }
    }
}
