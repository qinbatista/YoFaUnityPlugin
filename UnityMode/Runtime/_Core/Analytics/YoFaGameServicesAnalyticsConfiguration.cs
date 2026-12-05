using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    public sealed class YoFaGameServicesAnalyticsContributor : IYoFaGameServicesModuleContributor
    {
        public GameServiceModule Module => GameServiceModule.Analytics;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return AnalyticsProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            AnalyticsProviderType providerType;
            if (!YoFaGameServicesAnalyticsConfiguration.TryGetConfiguredProvider(out providerType))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            if (platform == ServicePlatform.Custom) providerType = AnalyticsProviderType.None;
            selection = new ProviderBuildSelection(AnalyticsProviderBuildDefinitions.Get(providerType), YoFaGameServicesAnalyticsConfiguration.GetProviderSettings(providerType));
            return true;
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            if (!TryGetBuildSelection(platform, out selection)) return ServiceResult.Failure(ServiceError.Configuration, "Analytics has an unknown configured provider.");
            if (selection.Definition.ProviderName == AnalyticsProviderType.GameAnalytics.ToString()) return selection.Settings.ValidateRequired("gameKey");
            return ServiceResult.Success();
        }
    }

    public static class YoFaGameServicesAnalyticsConfiguration
    {
        public static bool TryGetConfiguredProvider(out AnalyticsProviderType providerType)
        {
            return YoFaGameServicesConfigurationCore.TryParseProvider(YoFaGameServicesProjectConfiguration.LoadRequired().AnalyticsProvider, out providerType);
        }

        public static ProviderSettings GetProviderSettings(AnalyticsProviderType providerType)
        {
            YoFaGameServicesProjectConfiguration configuration = YoFaGameServicesProjectConfiguration.LoadRequired();
            Dictionary<string, string> values = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(configuration.AnalyticsEnvironment)) values["environment"] = configuration.AnalyticsEnvironment;
            if (providerType == AnalyticsProviderType.GameAnalytics && !string.IsNullOrWhiteSpace(configuration.AnalyticsProviderValue)) values["gameKey"] = configuration.AnalyticsProviderValue;
            return values.Count == 0 ? ProviderSettings.Empty : new ProviderSettings(values);
        }

        public static Task<ServiceResult> Initialize(AnalyticsProviderType providerType, CancellationToken cancellationToken = default(CancellationToken))
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            return AnalyticsServices.InitializeAsync(providerType, GetProviderSettings(providerType), YoFaGameServicesCore.Environment, cancellationToken);
        }
    }
}
