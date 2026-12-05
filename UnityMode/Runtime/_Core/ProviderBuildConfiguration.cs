using System;
using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class YoFaGameServicesBuildConfigurationAttribute : Attribute
    {
    }

    public sealed class ProviderBuildDefinition
    {
        private readonly IReadOnlyList<ServicePlatform> _supportedPlatforms;

        public string ModuleName { get; }
        public string ProviderName { get; }
        public string DefineSymbol { get; }
        public string RequiredPackageName { get; }
        public string ProviderAssemblyName { get; }
        public bool IsImplementationComplete { get; }
        public IReadOnlyList<ServicePlatform> SupportedPlatforms => _supportedPlatforms;

        public ProviderBuildDefinition(string moduleName, string providerName, string defineSymbol, string requiredPackageName, string providerAssemblyName, bool isImplementationComplete, params ServicePlatform[] supportedPlatforms)
        {
            ModuleName = moduleName;
            ProviderName = providerName;
            DefineSymbol = defineSymbol;
            RequiredPackageName = requiredPackageName;
            ProviderAssemblyName = providerAssemblyName;
            IsImplementationComplete = isImplementationComplete;
            _supportedPlatforms = supportedPlatforms ?? new ServicePlatform[0];
        }

        public bool Supports(ServicePlatform platform)
        {
            if (_supportedPlatforms.Count == 0) return true;

            foreach (ServicePlatform supportedPlatform in _supportedPlatforms)
            {
                if (supportedPlatform == platform) return true;
            }

            return false;
        }
    }

    public struct ProviderBuildSelection
    {
        public ProviderBuildDefinition Definition { get; }
        public ProviderSettings Settings { get; }

        public ProviderBuildSelection(ProviderBuildDefinition definition, ProviderSettings settings)
        {
            Definition = definition;
            Settings = settings ?? global::YoFaUnityPlugin.YoFaGameServices.ProviderSettings.Empty;
        }
    }

    public interface IYoFaGameServicesBuildConfiguration
    {
        string GameName { get; }
        ServicePlatform ResolvePlatform(ServiceBuildTarget buildTarget);
        IReadOnlyList<ProviderBuildSelection> GetProviderSelections(ServicePlatform platform);
        IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions();
        IReadOnlyList<ServiceResult> ValidateConfiguration(ServicePlatform platform);
    }
}
