using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;
#if ENABLE_UNITY_CONSENT
using UnityEngine.UnityConsent;
#endif

namespace YoFaUnityPlugin.YoFaGameServices.Analytics.Providers.UnityAnalytics
{
    /// <summary>Unity SDK adapter for automatic lifecycle events and one named manual custom-event path.</summary>
    public sealed class UnityAnalyticsProvider : AnalyticsServiceBase, IAnalyticsDataDeletionService
    {
        private bool _consentGranted;
        public override async Task<ServiceResult> InitializeAsync(AnalyticsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServiceResult validation = await base.InitializeAsync(config, cancellationToken);
            if (!validation.Succeeded) return validation;

            Status = ServiceStatus.Initializing;
            try
            {
                ServiceResult unityServices = await YoFaGamesUnityProviderRuntime.InitializeAsync();
                if (!unityServices.Succeeded)
                {
                    Status = ServiceStatus.Failed;
                    return unityServices;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    Status = ServiceStatus.Uninitialized;
                    return ServiceResult.Failure(ServiceError.Cancelled, "Analytics initialization was cancelled.");
                }

#if ENABLE_UNITY_CONSENT
                ConsentState consentState = EndUserConsent.GetConsentState();
                consentState.AnalyticsIntent = ConsentStatus.Granted;
                EndUserConsent.SetConsentState(consentState);
#else
                Unity.Services.Analytics.AnalyticsService.Instance.StartDataCollection();
#endif
                _consentGranted = true;
                Status = ServiceStatus.Ready;
                return ServiceResult.Success("Unity Analytics is initialized for the game lifetime.");
            }
            catch (Exception exception)
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Analytics initialization failed: " + exception.Message);
            }
        }

        public override void Track(string eventName)
        {
            if (Status != ServiceStatus.Ready || string.IsNullOrWhiteSpace(eventName)) return;
            ServiceResult result;
            try { result = RecordEvent(new AnalyticsEventData(eventName)); }
            catch (ArgumentException) { return; }
            if (!result.Succeeded && result.Error != ServiceError.Disabled) Debug.LogWarning("YoFaGameServices could not record Unity Analytics event '" + eventName + "': " + result.Message);
        }

        public override ServiceResult RecordEvent(AnalyticsEventData eventData)
        {
            if (eventData == null) return ServiceResult.Failure(ServiceError.Configuration, "Analytics event data is required.");
            if (Status != ServiceStatus.Ready) return ServiceResult.Failure(ServiceError.NotInitialized, "Unity Analytics is not initialized.");
            if (!_consentGranted) return ServiceResult.Failure(ServiceError.Disabled, "Unity Analytics consent is not granted.");
            try
            {
                Unity.Services.Analytics.CustomEvent customEvent = new Unity.Services.Analytics.CustomEvent(eventData.EventName);
                foreach (KeyValuePair<string, object> parameter in eventData.Parameters) customEvent.Add(parameter.Key, parameter.Value);
                Unity.Services.Analytics.AnalyticsService.Instance.RecordEvent(customEvent);
                return ServiceResult.Success("Unity Analytics accepted the event locally; delivery and ingestion are unverified.");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Analytics local record failed: " + exception.GetType().Name);
            }
        }

        public override ServiceResult RequestFlush()
        {
            if (Status != ServiceStatus.Ready) return ServiceResult.Failure(ServiceError.NotInitialized, "Unity Analytics is not initialized.");
            if (!_consentGranted) return ServiceResult.Failure(ServiceError.Disabled, "Unity Analytics consent is not granted.");
            try
            {
                Unity.Services.Analytics.AnalyticsService.Instance.Flush();
                return ServiceResult.Success("Unity Analytics flush requested locally; upload and ingestion are unverified.");
            }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Unknown, "Unity Analytics flush request failed: " + exception.GetType().Name); }
        }

        public override ServiceResult SetConsent(bool consentGranted)
        {
            if (!consentGranted) _consentGranted = false;
            try
            {
#if ENABLE_UNITY_CONSENT
                ConsentState consentState = EndUserConsent.GetConsentState();
                consentState.AnalyticsIntent = consentGranted ? ConsentStatus.Granted : ConsentStatus.Denied;
                EndUserConsent.SetConsentState(consentState);
#else
                if (consentGranted) Unity.Services.Analytics.AnalyticsService.Instance.StartDataCollection();
                else Unity.Services.Analytics.AnalyticsService.Instance.StopDataCollection();
#endif
                _consentGranted = consentGranted;
                return ServiceResult.Success();
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Analytics consent update failed: " + exception.Message);
            }
        }

        public async Task<ServiceResult> RequestDataDeletionAsync()
        {
            try
            {
                ServiceResult initialized = await YoFaGamesUnityProviderRuntime.InitializeAsync();
                if (!initialized.Succeeded) return initialized;
                ServiceResult consent = SetConsent(false);
                if (!consent.Succeeded) return consent;
                Unity.Services.Analytics.AnalyticsService.Instance.RequestDataDeletion();
                return ServiceResult.Success("The Analytics SDK persisted its deletion request; server purge completion is not acknowledged by this API.");
            }
            catch (Exception exception) { return ServiceResult.Failure(ServiceError.Unknown, "Analytics deletion request failed: " + exception.GetType().Name); }
        }
    }

    public sealed class UnityAnalyticsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AnalyticsServices.RegisterProvider(AnalyticsProviderType.UnityAnalytics, () => new UnityAnalyticsProvider());
        }
    }
}
