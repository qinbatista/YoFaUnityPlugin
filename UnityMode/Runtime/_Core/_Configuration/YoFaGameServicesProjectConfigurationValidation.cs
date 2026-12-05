using System;
using System.Collections.Generic;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    public sealed partial class YoFaGameServicesProjectConfiguration
    {
        public IReadOnlyList<string> ValidatePortableStructure()
        {
            return ValidatePortableStructure(GetInstalledModules());
        }

        public IReadOnlyList<string> ValidatePortableStructure(IReadOnlyList<GameServiceModule> modules)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            return ValidateStructure(modules, UsesUnityChannel(modules));
        }

        public IReadOnlyList<string> ValidateBuildStructure(ServicePlatform platform, IReadOnlyList<GameServiceModule> modules, out bool requiresUnityCloud)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            requiresUnityCloud = false;
            List<string> errors = new List<string>();
            foreach (GameServiceModule module in modules)
            {
                IYoFaGameServicesModuleContributor contributor;
                if (!YoFaGameServicesModuleRegistry.TryGetContributor(module, out contributor))
                {
                    errors.Add(module + " module is selected by the build profile but its assembly is not installed.");
                    continue;
                }

                ProviderBuildSelection selection;
                if (!contributor.TryGetBuildSelection(platform, out selection)) errors.Add(module + " is not mapped for " + platform + ".");
                else if (selection.Definition == null) errors.Add(module + " selected provider has no build definition.");
                else if (GetChannel(module) == YoFaGameServicesChannel.Unity && selection.Definition.ProviderName != "None" && selection.Definition.ProviderName != "Fake") requiresUnityCloud = true;
            }

            errors.AddRange(ValidateStructure(modules, requiresUnityCloud));
            return errors.AsReadOnly();
        }

        private IReadOnlyList<string> ValidateStructure(IReadOnlyList<GameServiceModule> modules, bool requiresUnityCloud)
        {
            HashSet<GameServiceModule> installedModules = new HashSet<GameServiceModule>(modules);
            List<string> errors = new List<string>();
            if (string.IsNullOrWhiteSpace(GameName)) errors.Add("Project Game Name is required.");
            if (!Enum.IsDefined(typeof(YoFaGameServicesEnvironmentMode), EnvironmentMode)) errors.Add("The common Environment selection is invalid.");
            if (_channelConfiguration == null) errors.Add("The common Channel configuration is required.");
            else if (!Enum.IsDefined(typeof(YoFaGameServicesConfigurationChannel), ChannelConfigurationSelection)) errors.Add("The common Channel selection is invalid.");
            if (requiresUnityCloud && string.IsNullOrWhiteSpace(UnityCloudProjectId)) errors.Add("The Unity Channel Cloud Project ID is required.");
            else if (requiresUnityCloud)
            {
                Guid cloudProjectId;
                if (!Guid.TryParseExact(UnityCloudProjectId, "D", out cloudProjectId)) errors.Add("The Unity Channel Cloud Project ID must use the standard GUID format.");
            }
            if (_channelConfiguration != null)
            {
                foreach (YoFaGameServicesConfigurationChannel channel in Enum.GetValues(typeof(YoFaGameServicesConfigurationChannel)))
                {
                    IReadOnlyList<YoFaGameServicesChannelValueConfiguration> values = _channelConfiguration.GetValues(channel);
                    if (channel != YoFaGameServicesConfigurationChannel.Unity && values != null && values.Count > 0) ValidateChannelValues(errors, channel, values);
                }
            }
            foreach (GameServiceModule module in modules)
            {
                if (!Enum.IsDefined(typeof(YoFaGameServicesChannel), GetChannel(module))) errors.Add("The " + module + " Channel selection is invalid.");
            }
            if (installedModules.Contains(GameServiceModule.Analytics))
            {
                if (string.IsNullOrWhiteSpace(AnalyticsProvider)) errors.Add("Analytics Provider is required.");
                if (string.IsNullOrWhiteSpace(AnalyticsEnvironment)) errors.Add("Analytics Environment is required.");
            }
            ValidatePlatforms(errors, modules);
            if (installedModules.Contains(GameServiceModule.IAP)) ValidateInAppPurchaseProducts(errors);
            if (installedModules.Contains(GameServiceModule.Ads)) ValidateAdsPlacements(errors);
            return errors.AsReadOnly();
        }

        /// <summary>Validates the SO values consumed by the complete diagnostic scene.</summary>
        public IReadOnlyList<string> ValidateTestValues()
        {
            return ValidateTestValues(GetInstalledModules());
        }

        /// <summary>Validates diagnostic values only for the explicitly selected test modules.</summary>
        public IReadOnlyList<string> ValidateTestValues(IReadOnlyList<GameServiceModule> modules)
        {
            HashSet<GameServiceModule> selectedModules = new HashSet<GameServiceModule>(modules);
            List<string> errors = new List<string>();
            if (selectedModules.Contains(GameServiceModule.Analytics) && (_analyticsEvents == null || _analyticsEvents.Count != 1 || string.IsNullOrWhiteSpace(_analyticsEvents[0]))) errors.Add("Exactly one non-empty Analytics test event is required.");
            if (selectedModules.Contains(GameServiceModule.CloudSave) && (_cloudSaveTests == null || _cloudSaveTests.Count != 1 || _cloudSaveTests[0] == null || string.IsNullOrWhiteSpace(_cloudSaveTests[0].SlotId) || string.IsNullOrWhiteSpace(_cloudSaveTests[0].Payload))) errors.Add("Exactly one complete Cloud Save test value is required.");
            if (selectedModules.Contains(GameServiceModule.RemoteConfig) && (_remoteConfigTests == null || _remoteConfigTests.Count != 1 || _remoteConfigTests[0] == null || string.IsNullOrWhiteSpace(_remoteConfigTests[0].Key))) errors.Add("Exactly one complete Remote Config test value is required.");
            if (selectedModules.Contains(GameServiceModule.CrashReporting) && (_controlledNonFatalMessages == null || _controlledNonFatalMessages.Count != 1 || string.IsNullOrWhiteSpace(_controlledNonFatalMessages[0]))) errors.Add("Exactly one controlled non-fatal test message is required.");
            if (selectedModules.Contains(GameServiceModule.Ads) && (_adsPlacements == null || _adsPlacements.Count == 0)) errors.Add("At least one Ads placement is required.");
            return errors.AsReadOnly();
        }

        private static void ValidateChannelValues(List<string> errors, YoFaGameServicesConfigurationChannel channel, IReadOnlyList<YoFaGameServicesChannelValueConfiguration> values)
        {
            if (values == null || values.Count == 0)
            {
                errors.Add("The " + channel + " Channel configuration requires at least one value row.");
                return;
            }

            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (YoFaGameServicesChannelValueConfiguration value in values)
            {
                if (value == null || string.IsNullOrWhiteSpace(value.Key)) errors.Add("The " + channel + " Channel configuration contains an empty key.");
                else if (!keys.Add(value.Key)) errors.Add("The " + channel + " Channel configuration keys must be unique.");
            }
        }

        private void ValidatePlatforms(List<string> errors, IReadOnlyList<GameServiceModule> modules)
        {
            HashSet<ServicePlatform> platforms = new HashSet<ServicePlatform>();
            if (_platforms == null)
            {
                errors.Add("Per-platform Provider rows are missing.");
                return;
            }

            foreach (YoFaGameServicesPlatformConfiguration configuredPlatform in _platforms)
            {
                if (!platforms.Add(configuredPlatform.Platform)) errors.Add("Duplicate Provider row for " + configuredPlatform.Platform + ".");
                foreach (GameServiceModule module in modules)
                {
                    if (module == GameServiceModule.Analytics) continue;
                    if (string.IsNullOrWhiteSpace(configuredPlatform.GetProviderName(module))) errors.Add("Provider name for " + module + " is missing on " + configuredPlatform.Platform + ".");
                }
            }

            foreach (ServicePlatform platform in Enum.GetValues(typeof(ServicePlatform)))
            {
                if (!platforms.Contains(platform)) errors.Add("Missing Provider row for " + platform + ".");
            }
        }

        private void ValidateInAppPurchaseProducts(List<string> errors)
        {
            if (!Enum.IsDefined(typeof(YoFaGameServicesInAppPurchaseWalletBackend), _inAppPurchaseWalletBackend)) errors.Add("The IAP wallet backend selection is invalid.");
            if (_inAppPurchaseWalletBackend == YoFaGameServicesInAppPurchaseWalletBackend.ReceiverServer &&
                (string.IsNullOrWhiteSpace(InAppPurchaseReceiverBackendId) || InAppPurchaseReceiverBackendId != InAppPurchaseReceiverBackendId.Trim()))
                errors.Add("Receiver-server IAP requires an exact nonempty backend registration ID.");
            if (_inAppPurchaseProducts == null || _inAppPurchaseProducts.Count == 0)
            {
                errors.Add("At least one IAP product is required.");
                return;
            }

            HashSet<string> productIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> appleProductIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> googlePlayProductIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (YoFaGameServicesInAppPurchaseProductConfiguration product in _inAppPurchaseProducts)
            {
                if (product == null)
                {
                    errors.Add("An IAP product entry is missing.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(product.Name)) errors.Add("The IAP product name is required.");
                if (string.IsNullOrWhiteSpace(product.Description)) errors.Add("The IAP product description is required.");
                if (!YoFaGameServicesProductId.IsCanonical(product.ProductId)) errors.Add(YoFaGameServicesProductId.GetValidationMessage(product.ProductId));
                if (!YoFaGameServicesProductId.IsCanonical(product.AppleProductId)) errors.Add(YoFaGameServicesProductId.GetValidationMessage(product.AppleProductId));
                if (!YoFaGameServicesProductId.IsCanonical(product.GooglePlayProductId)) errors.Add(YoFaGameServicesProductId.GetValidationMessage(product.GooglePlayProductId));
                if (!YoFaGameServicesProductId.IsCanonicalEconomyResourceId(product.EconomyPurchaseId)) errors.Add(YoFaGameServicesProductId.GetEconomyValidationMessage(product.EconomyPurchaseId));
                if (!productIds.Add(product.ProductId)) errors.Add("IAP product IDs must be unique.");
                if (!appleProductIds.Add(product.AppleProductId)) errors.Add("Apple IAP product IDs must be unique.");
                if (!googlePlayProductIds.Add(product.GooglePlayProductId)) errors.Add("Google Play IAP product IDs must be unique.");
                if (product.Quantity <= 0) errors.Add("The IAP test product requires a positive quantity.");
                if (product.Currency.Length != 3) errors.Add("The IAP test product requires a three-letter currency code.");
                decimal price;
                if (!product.TryGetPrice(out price)) errors.Add("The IAP test product price must use invariant-culture numeric format.");
            }
        }

        private void ValidateAdsPlacements(List<string> errors)
        {
            if (_adsPlacements == null || _adsPlacements.Count == 0)
            {
                if (_platforms != null)
                {
                    foreach (YoFaGameServicesPlatformConfiguration platform in _platforms)
                    {
                        if (platform.GetProviderName(GameServiceModule.Ads) != "None")
                        {
                            errors.Add("At least one Ads placement is required.");
                            break;
                        }
                    }
                }
                return;
            }

            HashSet<string> placementIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (YoFaGameServicesAdsPlacementConfiguration placement in _adsPlacements)
            {
                if (placement == null)
                {
                    errors.Add("An Ads placement entry is missing.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(placement.PlacementId)) errors.Add("The Ads placement requires a local Placement ID.");
                else if (!placementIds.Add(placement.PlacementId)) errors.Add("Ads placement IDs must be unique.");
                if (placement.Format == YoFaGameServicesAdFormat.Rewarded && (string.IsNullOrWhiteSpace(placement.RewardItemId) || placement.RewardQuantity <= 0)) errors.Add("Each rewarded Ads placement requires an item ID and positive quantity.");
            }
        }
    }
}
