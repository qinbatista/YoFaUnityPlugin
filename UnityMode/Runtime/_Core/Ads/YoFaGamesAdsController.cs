using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.Ads;

namespace YoFaUnityPlugin
{
    /// <summary>Feature-owned Ads controller that initializes and releases its provider around each show request.</summary>
    public sealed class YoFaGamesAdsController
    {
        private static readonly YoFaGamesAdsController _instance = new YoFaGamesAdsController();
        private bool _isInitialized;
        private bool _isShowing;

        private YoFaGamesAdsController()
        {
        }

        public static YoFaGamesAdsController Instance => _instance;
        public bool IsInitialized => _isInitialized;
        public IReadOnlyList<AdsCatalogCore.PlacementId> Placements => YoFaGameServicesAdsContributor.CreatePlacements();
        public AdsCatalogCore.PlacementId RewardedCoins => YoFaGameServicesAdsContributor.GetPlacement(YoFaGameServicesAdPlacementPurpose.RewardedCoins);
        public event Action<AdShowResult> ShowCompleted;

        internal async Task<ServiceResult> InitializeProvider()
        {
            if (_isInitialized) return ServiceResult.Success("Ads are already initialized.");
            ServiceResult result = await YoFaGameServicesAdsContributor.InitializeProvider();
            _isInitialized = result.Succeeded;
            return result;
        }

        internal async Task ShutdownProvider()
        {
            _isInitialized = false;
            await AdsServices.ShutdownAsync();
        }

        // code-gate: semantic-boundary=Public void trigger owns the async provider call and publishes one final Ads result event.
        public void Show(AdsCatalogCore.PlacementId placement)
        {
            RunShow(placement);
        }

        // code-gate: semantic-boundary=Resolves one SO-owned code key before starting the public Ads operation.
        public void Show(string placementId)
        {
            foreach (AdsCatalogCore.PlacementId placement in Placements)
            {
                if (!string.Equals(placement.Id, placementId, StringComparison.Ordinal)) continue;
                RunShow(placement);
                return;
            }

            PublishShowCompleted(AdShowResult.Failure(placementId ?? string.Empty, ServiceError.Configuration, "The project configuration has no Ads placement for '" + (placementId ?? string.Empty) + "'."));
        }

        private async void RunShow(AdsCatalogCore.PlacementId placement)
        {
            if (_isShowing)
            {
                PublishShowCompleted(AdShowResult.Failure(placement.Id, ServiceError.DuplicateOperation, "An Ads operation is already in progress."));
                return;
            }

            try
            {
                ServiceResult validation = YoFaGameServicesAdsContributor.ValidateOneShotPlacement(placement.Id);
                if (!validation.Succeeded)
                {
                    PublishShowCompleted(AdShowResult.Failure(placement.Id, validation.Error, validation.Message));
                    return;
                }
            }
            catch (Exception exception)
            {
                PublishShowCompleted(AdShowResult.Failure(placement.Id, ServiceError.Configuration, exception.Message));
                return;
            }

            _isShowing = true;
            AdShowResult result;
            try
            {
                ServiceResult initializationResult = await InitializeProvider();
                result = initializationResult.Succeeded
                    ? await AdsServices.Default.ShowAsync(placement.Id)
                    : AdShowResult.Failure(placement.Id, initializationResult.Error, initializationResult.Message);
            }
            catch (Exception exception)
            {
                result = AdShowResult.Failure(placement.Id, ServiceError.Unknown, "Ads show failed: " + exception.Message);
            }

            try
            {
                await ShutdownProvider();
            }
            catch (Exception exception)
            {
                result = AdShowResult.Failure(placement.Id, ServiceError.Unknown, "Ads provider release failed: " + exception.Message);
            }
            finally
            {
                _isShowing = false;
            }

            PublishShowCompleted(result);
        }

        private void PublishShowCompleted(AdShowResult result)
        {
            Action<AdShowResult> listeners = ShowCompleted;
            if (listeners == null) return;
            foreach (Action<AdShowResult> listener in listeners.GetInvocationList())
            {
                try
                {
                    listener(result);
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(exception);
                }
            }
        }
    }
}
