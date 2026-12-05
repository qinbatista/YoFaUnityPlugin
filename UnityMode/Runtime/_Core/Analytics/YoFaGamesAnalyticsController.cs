using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.Analytics;

namespace YoFaUnityPlugin
{
    /// <summary>Game-facing analytics provider names. Provider SDK details stay inside the selected adapter.</summary>
    public enum YoFaGamesAnalyticsProvider
    {
        None,
        Fake,
        Unity,
        GameAnalytics,
        Custom
    }

    /// <summary>Long-lived singleton Analytics entry point with one provider-neutral manual tracking call.</summary>
    public sealed class YoFaGamesAnalyticsController
    {
        private static readonly YoFaGamesAnalyticsController _instance = new YoFaGamesAnalyticsController();

        private readonly List<AnalyticsEventData> _pendingEvents = new List<AnalyticsEventData>();
        private YoFaGamesAnalyticsProvider _initializedProvider = YoFaGamesAnalyticsProvider.None;
        private YoFaGamesAnalyticsProvider _initializingProvider = YoFaGamesAnalyticsProvider.None;
        private Task<ServiceResult> _initializationTask;
        private ServiceResult _lastInitializationResult;
        private bool _hasInitializationResult;
        private bool _consentGranted;
        private CancellationTokenSource _initializationCancellation;

        private YoFaGamesAnalyticsController()
        {
        }

        public static YoFaGamesAnalyticsController Instance => _instance;

        public bool IsInitialized => _initializedProvider != YoFaGamesAnalyticsProvider.None && AnalyticsServices.CurrentProviderType != AnalyticsProviderType.None;
        public bool IsInitializing => _initializationTask != null;
        public bool HasConsent => _consentGranted;
        public event Action<ServiceResult> InitializationCompleted;
        public event Action<AnalyticsEventData, ServiceResult> TrackingCompleted;
        public event Action<ServiceResult> FlushRequested;

        /// <summary>Initializes one explicit provider once for the game lifetime after the game has obtained player consent.</summary>
        public void Initialize(YoFaGamesAnalyticsProvider providerName)
        {
            _consentGranted = true;
            if (_initializationTask == null && AnalyticsServices.CurrentProviderType == AnalyticsProviderType.None) _initializedProvider = YoFaGamesAnalyticsProvider.None;

            AnalyticsProviderType providerType;
            if (!TryGetCoreProvider(providerName, out providerType))
            {
                string message = GetUnsupportedProviderMessage(providerName);
                Debug.LogWarning("YoFaGameServices Analytics: " + message);
                PublishInitializationCompleted(ServiceResult.Failure(ServiceError.Configuration, message));
                return;
            }

            if (providerName != YoFaGamesAnalyticsProvider.Fake && providerName != YoFaGamesAnalyticsProvider.Unity)
            {
                string message = GetUnsupportedProviderMessage(providerName);
                Debug.LogWarning("YoFaGameServices Analytics: " + message);
                PublishInitializationCompleted(ServiceResult.Failure(ServiceError.ProviderUnavailable, message));
                return;
            }

            if (_initializedProvider != YoFaGamesAnalyticsProvider.None)
            {
                if (providerName != _initializedProvider)
                {
                    string message = "Analytics is already initialized with " + _initializedProvider + ".";
                    Debug.LogWarning("YoFaGameServices " + message);
                    PublishInitializationCompleted(ServiceResult.Failure(ServiceError.Configuration, message));
                }
                else
                {
                    PublishInitializationCompleted(AnalyticsServices.Default.SetConsent(true));
                }

                return;
            }

            Task<ServiceResult> initializationTask = _initializationTask;
            if (initializationTask == null)
            {
                _initializingProvider = providerName;
                _hasInitializationResult = false;
                _initializationCancellation = new CancellationTokenSource();
                initializationTask = InitializeProviderAsync(providerType);
                _initializationTask = initializationTask;
                ObserveInitialization(initializationTask, providerName);
            }
            else if (_initializingProvider != providerName)
            {
                string message = "Analytics is initializing " + _initializingProvider + ", not " + providerName + ".";
                Debug.LogWarning("YoFaGameServices " + message);
                PublishInitializationCompleted(ServiceResult.Failure(ServiceError.Configuration, message));
            }
        }

        /// <summary>Queues one manual event through the initialized provider without exposing SDK event types.</summary>
        public void Track(YoFaGamesAnalyticsProvider providerName, string eventName)
        {
            if (!_consentGranted) return;
            Track(providerName, eventName, null);
        }

        /// <summary>Records an immutable snapshot of primitive parameters; completion is local, not Cloud ingestion.</summary>
        public void Track(YoFaGamesAnalyticsProvider providerName, string eventName, IEnumerable<KeyValuePair<string, object>> parameters)
        {
            AnalyticsEventData eventData;
            try { eventData = new AnalyticsEventData(eventName, parameters); }
            catch (ArgumentException exception)
            {
                Debug.LogWarning("YoFaGameServices Analytics: " + exception.Message);
                PublishTrackingCompleted(null, ServiceResult.Failure(ServiceError.Configuration, exception.Message));
                return;
            }
            TrackEvent(providerName, eventData);
        }

        private void TrackEvent(YoFaGamesAnalyticsProvider providerName, AnalyticsEventData eventData)
        {
            if (eventData == null)
            {
                PublishTrackingCompleted(null, ServiceResult.Failure(ServiceError.Configuration, "Analytics event data is required."));
                return;
            }
            if (!_consentGranted)
            {
                PublishTrackingCompleted(eventData, ServiceResult.Failure(ServiceError.Disabled, "Analytics consent is not granted."));
                return;
            }
            if (_initializationTask == null && AnalyticsServices.CurrentProviderType == AnalyticsProviderType.None) _initializedProvider = YoFaGamesAnalyticsProvider.None;

            if (_initializedProvider != YoFaGamesAnalyticsProvider.None)
            {
                if (providerName != _initializedProvider)
                {
                    Debug.LogWarning("YoFaGameServices Analytics is initialized with " + _initializedProvider + ", not " + providerName + ".");
                    PublishTrackingCompleted(eventData, ServiceResult.Failure(ServiceError.Configuration, "Analytics provider selection does not match the initialized provider."));
                    return;
                }

                ServiceResult result;
                try
                {
                    IAnalyticsEventService eventService = AnalyticsServices.Default as IAnalyticsEventService;
                    if (eventService != null) result = eventService.RecordEvent(eventData);
                    else if (eventData.Parameters.Count != 0) result = ServiceResult.Failure(ServiceError.ProviderUnavailable, "The legacy Analytics adapter cannot preserve event parameters.");
                    else
                    {
                        AnalyticsServices.Default.Track(eventData.EventName);
                        result = ServiceResult.Success("Named event handed to the legacy local adapter; delivery is unverified.");
                    }
                }
                catch (Exception exception) { result = ServiceResult.Failure(ServiceError.Unknown, "Analytics local record failed: " + exception.GetType().Name); }
                PublishTrackingCompleted(eventData, result);
                return;
            }

            if (_initializationTask != null)
            {
                if (providerName != _initializingProvider)
                {
                    Debug.LogWarning("YoFaGameServices Analytics is initializing " + _initializingProvider + ", not " + providerName + ".");
                    PublishTrackingCompleted(eventData, ServiceResult.Failure(ServiceError.Configuration, "Analytics provider selection does not match the initializing provider."));
                    return;
                }

                _pendingEvents.Add(eventData);
                return;
            }

            if (_hasInitializationResult && !_lastInitializationResult.Succeeded)
            {
                Debug.LogWarning("YoFaGameServices Analytics could not track '" + eventData.EventName + "' because initialization failed: " + _lastInitializationResult.Error + " " + _lastInitializationResult.Message);
                PublishTrackingCompleted(eventData, _lastInitializationResult);
                return;
            }

            Debug.LogWarning("YoFaGameServices Analytics: call Initialize(provider) before Track(provider, eventName).");
            PublishTrackingCompleted(eventData, ServiceResult.Failure(ServiceError.NotInitialized, "Initialize Analytics before tracking events."));
        }

        /// <summary>Requests a local provider flush. Completion is not an upload acknowledgement or ingestion result.</summary>
        public void Flush(YoFaGamesAnalyticsProvider providerName)
        {
            ServiceResult result;
            if (!_consentGranted) result = ServiceResult.Failure(ServiceError.Disabled, "Analytics consent is not granted.");
            else if (_initializationTask != null) result = ServiceResult.Failure(ServiceError.Pending, "Analytics is still initializing.");
            else if (_initializedProvider == YoFaGamesAnalyticsProvider.None || AnalyticsServices.CurrentProviderType == AnalyticsProviderType.None) result = ServiceResult.Failure(ServiceError.NotInitialized, "Initialize Analytics before requesting a flush.");
            else if (providerName != _initializedProvider) result = ServiceResult.Failure(ServiceError.Configuration, "Analytics provider selection does not match the initialized provider.");
            else
            {
                try
                {
                    IAnalyticsEventService eventService = AnalyticsServices.Default as IAnalyticsEventService;
                    result = eventService == null ? ServiceResult.Failure(ServiceError.ProviderUnavailable, "The legacy Analytics adapter has no explicit flush capability.") : eventService.RequestFlush();
                }
                catch (Exception exception) { result = ServiceResult.Failure(ServiceError.Unknown, "Analytics flush request failed: " + exception.GetType().Name); }
            }
            Action<ServiceResult> listeners = FlushRequested;
            if (listeners == null) return;
            foreach (Action<ServiceResult> listener in listeners.GetInvocationList())
            {
                try { listener(result); } catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        private async Task<ServiceResult> InitializeProviderAsync(AnalyticsProviderType providerType)
        {
            return await YoFaGameServicesAnalyticsConfiguration.Initialize(providerType, _initializationCancellation.Token);
        }

        private async void ObserveInitialization(Task<ServiceResult> initializationTask, YoFaGamesAnalyticsProvider providerName)
        {
            ServiceResult result;
            try
            {
                result = await initializationTask;
            }
            catch (OperationCanceledException)
            {
                result = ServiceResult.Failure(ServiceError.Cancelled, "Analytics initialization was cancelled after consent withdrawal.");
            }
            catch (Exception exception)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, "Analytics initialization failed: " + exception.Message);
            }

            if (ReferenceEquals(_initializationTask, initializationTask))
            {
                _initializationTask = null;
                _initializingProvider = YoFaGamesAnalyticsProvider.None;
                _initializationCancellation.Dispose();
                _initializationCancellation = null;
            }

            _lastInitializationResult = result;
            _hasInitializationResult = true;
            if (!result.Succeeded)
            {
                _initializedProvider = YoFaGamesAnalyticsProvider.None;
                // A player may grant consent again while the cancelled initialization is finishing.
                if (_consentGranted && result.Error == ServiceError.Cancelled)
                {
                    Initialize(providerName);
                    return;
                }
                if (_pendingEvents.Count > 0)
                {
                    int pendingEventCount = _pendingEvents.Count;
                    DropPendingEvents(result);
                    Debug.LogWarning("YoFaGameServices Analytics dropped " + pendingEventCount + " queued event(s) because initialization failed: " + result.Error + " " + result.Message);
                }

                Debug.LogWarning("YoFaGameServices Analytics initialization failed: " + result.Error + " " + result.Message);
                PublishInitializationCompleted(result);
                return;
            }

            _initializedProvider = providerName;
            if (_consentGranted) FlushPendingEvents();
            else
            {
                ServiceResult withdrawal = AnalyticsServices.Default.SetConsent(false);
                if (!withdrawal.Succeeded) result = withdrawal;
            }
            PublishInitializationCompleted(result);
        }

        /// <summary>Withdraws player consent immediately, including queued events and pending initialization.</summary>
        public void SetConsent(bool consentGranted)
        {
            _consentGranted = consentGranted;
            if (!consentGranted)
            {
                if (_initializationCancellation != null) _initializationCancellation.Cancel();
            }

            if (_initializedProvider != YoFaGamesAnalyticsProvider.None)
            {
                ServiceResult result = AnalyticsServices.Default.SetConsent(consentGranted);
                if (!result.Succeeded) Debug.LogWarning("YoFaGameServices Analytics consent update failed: " + result.Error + " " + result.Message);
            }
            if (!consentGranted) DropPendingEvents(ServiceResult.Failure(ServiceError.Disabled, "Analytics consent was withdrawn before local recording."));
        }

        /// <summary>Withdraws consent and asks the real SDK to persist its deletion request; server purge remains asynchronous.</summary>
        public async Task<ServiceResult> RequestDataDeletionAsync(YoFaGamesAnalyticsProvider providerName)
        {
            if (providerName != YoFaGamesAnalyticsProvider.Unity) return ServiceResult.Failure(ServiceError.ProviderUnavailable, "Only the real Unity Analytics privacy adapter supports data deletion.");
            SetConsent(false);
            Task<ServiceResult> initialization = _initializationTask;
            if (initialization != null)
            {
                try { await initialization; }
                catch (OperationCanceledException) { }
            }
            return await AnalyticsServices.RequestDataDeletionAsync(AnalyticsProviderType.UnityAnalytics);
        }

        private void PublishInitializationCompleted(ServiceResult result)
        {
            Action<ServiceResult> listeners = InitializationCompleted;
            if (listeners == null) return;
            foreach (Action<ServiceResult> listener in listeners.GetInvocationList())
            {
                try { listener(result); } catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        private void FlushPendingEvents()
        {
            if (_pendingEvents.Count == 0) return;

            List<AnalyticsEventData> pendingEvents = new List<AnalyticsEventData>(_pendingEvents);
            _pendingEvents.Clear();
            foreach (AnalyticsEventData eventData in pendingEvents) TrackEvent(_initializedProvider, eventData);
        }

        private void DropPendingEvents(ServiceResult reason)
        {
            List<AnalyticsEventData> pendingEvents = new List<AnalyticsEventData>(_pendingEvents);
            _pendingEvents.Clear();
            foreach (AnalyticsEventData eventData in pendingEvents) PublishTrackingCompleted(eventData, reason);
        }

        private void PublishTrackingCompleted(AnalyticsEventData eventData, ServiceResult result)
        {
            Action<AnalyticsEventData, ServiceResult> listeners = TrackingCompleted;
            if (listeners == null) return;
            foreach (Action<AnalyticsEventData, ServiceResult> listener in listeners.GetInvocationList())
            {
                try { listener(eventData, result); } catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        private static bool TryGetCoreProvider(YoFaGamesAnalyticsProvider providerName, out AnalyticsProviderType providerType)
        {
            switch (providerName)
            {
                case YoFaGamesAnalyticsProvider.Fake:
                    providerType = AnalyticsProviderType.Fake;
                    return true;
                case YoFaGamesAnalyticsProvider.Unity:
                    providerType = AnalyticsProviderType.UnityAnalytics;
                    return true;
                case YoFaGamesAnalyticsProvider.GameAnalytics:
                    providerType = AnalyticsProviderType.GameAnalytics;
                    return true;
                case YoFaGamesAnalyticsProvider.Custom:
                    providerType = AnalyticsProviderType.Custom;
                    return true;
                default:
                    providerType = AnalyticsProviderType.None;
                    return false;
            }
        }

        private static string GetUnsupportedProviderMessage(YoFaGamesAnalyticsProvider providerName)
        {
            if (providerName == YoFaGamesAnalyticsProvider.GameAnalytics) return "GameAnalytics is reserved for a future provider adapter; Unity is the only production analytics provider currently linked.";
            if (providerName == YoFaGamesAnalyticsProvider.Custom) return "Custom analytics is reserved for a future provider adapter; Unity is the only production analytics provider currently linked.";
            return "Analytics provider must be Unity; Fake is test-only and is not a real integration.";
        }
    }
}
