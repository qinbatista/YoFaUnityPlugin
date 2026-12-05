using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public sealed class YoFaGameServicesCrashReportingContributor : IYoFaGameServicesModuleContributor, IYoFaGameServicesSessionParticipant
    {
        public GameServiceModule Module => GameServiceModule.CrashReporting;
        public bool SupportsInitialization => true;
        public int ShutdownOrder => 20;

        public IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions()
        {
            return CrashReportingProviderBuildDefinitions.All;
        }

        public bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection)
        {
            IReadOnlyDictionary<ServicePlatform, CrashReportingProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.CrashReporting, out providers, out error))
            {
                selection = default(ProviderBuildSelection);
                return false;
            }

            return YoFaGameServicesConfigurationCore.TryGetProviderSelection(providers, platform, CrashReportingProviderBuildDefinitions.Get, out selection);
        }

        public ServiceResult ValidateForBuild(ServicePlatform platform)
        {
            ProviderBuildSelection selection;
            return TryGetBuildSelection(platform, out selection) ? ServiceResult.Success() : ServiceResult.Failure(ServiceError.Configuration, "Crash Reporting has an unknown or missing provider for " + platform + ".");
        }

        public async Task<ServiceResult> InitializeAsync()
        {
            return await YoFaGamesCrashReportingController.Instance.InitializeProvider();
        }

        public async Task ShutdownAsync()
        {
            await YoFaGamesCrashReportingController.Instance.ShutdownProvider();
        }

        internal static Task<ServiceResult> InitializeProvider()
        {
            YoFaGameServicesConfigurationCore.ConfigurePlatform();
            if (CrashReportingServices.Default.Status == ServiceStatus.Ready) return Task.FromResult(ServiceResult.Success());
            IReadOnlyDictionary<ServicePlatform, CrashReportingProviderType> providers;
            string error;
            if (!YoFaGameServicesConfigurationCore.TryCreateProviderMap(GameServiceModule.CrashReporting, out providers, out error)) return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, error));
            return CrashReportingServices.InitializeAsync(providers, new Dictionary<ProviderTarget<CrashReportingProviderType>, ProviderSettings>(), YoFaGameServicesCore.Environment, CancellationToken.None);
        }
    }
}
