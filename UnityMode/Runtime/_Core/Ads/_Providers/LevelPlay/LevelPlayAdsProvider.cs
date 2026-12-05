using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.LevelPlay;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;

namespace YoFaUnityPlugin.YoFaGameServices.Ads.Providers.LevelPlay
{
    /// <summary>
    /// Isolated LevelPlay v9 adapter. Public game code sees only neutral Ads models and events.
    /// The package's automatic SDK initialization must remain disabled because this adapter owns LevelPlay.Init.
    /// </summary>
    public sealed class LevelPlayAdsProvider : AdsServiceBase
    {
        private static readonly object SdkInitializationGate = new object();
        private static bool _sdkInitializationInProgress;
        private static string _initializedAppKey = "";
        private static string _initializedPrivacyConfiguration = "";

        public override AdsCapabilities Capabilities { get; } = new AdsCapabilities(true, true, false, false);

        public override async Task<ServiceResult> InitializeAsync(AdsConfig config, CancellationToken cancellationToken = default(CancellationToken))
        {
            ServiceResult validation = await base.InitializeAsync(config, cancellationToken);
            if (!validation.Succeeded) return validation;

            string appKey;
            if (!config.ProviderSettings.TryGetValue("appKey", out appKey) || string.IsNullOrWhiteSpace(appKey) || appKey == "UPDATE_ME")
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Configuration, "LevelPlay requires an appKey from the Unity LevelPlay dashboard.");
            }

            bool? childDirected;
            bool? gdprConsent;
            bool? doNotSell;
            if (!TryReadPrivacyFlag(config.ProviderSettings, "coppa", out childDirected) || !TryReadPrivacyFlag(config.ProviderSettings, "gdprConsent", out gdprConsent) || !TryReadPrivacyFlag(config.ProviderSettings, "doNotSell", out doNotSell))
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Configuration, "LevelPlay privacy settings must be blank, true or false.");
            }
            if (childDirected == true)
            {
                gdprConsent = false;
                doNotSell = true;
            }
            string privacyConfiguration = childDirected.ToString() + ":" + gdprConsent.ToString() + ":" + doNotSell.ToString();
            ServiceResult gateResult;
#if YOFA_ADS_PLAYBACK_TEST
            UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=provider_levelplay");
#endif
            if (!TryBeginSdkInitialization(appKey, privacyConfiguration, out gateResult))
            {
                Status = gateResult.Succeeded ? ServiceStatus.Ready : ServiceStatus.Failed;
                return gateResult;
            }

            Status = ServiceStatus.Initializing;
            ServiceResult result = ServiceResult.Failure(ServiceError.Unknown, "LevelPlay initialization did not complete.");
            try
            {
                // These flags precede the sole SDK init. Ad-display opt-in is not tracking consent.
                if (childDirected.HasValue) LevelPlayPrivacySettings.SetCOPPA(childDirected.Value);
                if (gdprConsent.HasValue) LevelPlayPrivacySettings.SetGDPRConsent(gdprConsent.Value);
                if (doNotSell.HasValue) LevelPlayPrivacySettings.SetCCPA(doNotSell.Value);
                UnityEngine.Debug.Log("[YoFaGameServices][LevelPlay] privacy coppa=" + childDirected + " gdprConsent=" + gdprConsent + " doNotSell=" + doNotSell);
                result = await InitializeSdkAsync(appKey, config.InitializationTimeoutMilliseconds, cancellationToken);
            }
            catch (Exception exception)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, "LevelPlay initialization failed: " + exception.Message);
            }
            finally
            {
                EndSdkInitialization(appKey, privacyConfiguration, result);
            }

            Status = result.Succeeded ? ServiceStatus.Ready : ServiceStatus.Failed;
            return result;
        }

        protected override Task<AdShowResult> ShowExternalAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            if (placement.Format == AdFormat.Rewarded) return ShowRewardedAsync(placement, cancellationToken);
            if (placement.Format == AdFormat.Interstitial) return ShowInterstitialAsync(placement, cancellationToken);
            return Task.FromResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.UnsupportedPlatform, "One-shot LevelPlay Ads supports rewarded and interstitial formats only."));
        }

        private async Task<AdShowResult> ShowRewardedAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            LevelPlayRewardedAd ad = new LevelPlayRewardedAd(placement.ProviderPlacementId);
            RewardedAdCompletion completion = new RewardedAdCompletion(placement.CanonicalId);
            bool showRequested = false;
            Action<LevelPlayAdInfo> onLoaded = null;
            Action<LevelPlayAdError> onLoadFailed = null;
            Action<LevelPlayAdInfo, LevelPlayAdError> onDisplayFailed = null;
            Action<LevelPlayAdInfo, LevelPlayReward> onRewarded = null;
            Action<LevelPlayAdInfo> onClosed = null;
            CancellationTokenRegistration cancellationRegistration = default(CancellationTokenRegistration);

            onLoaded = (LevelPlayAdInfo adInfo) =>
            {
                if (cancellationToken.IsCancellationRequested || completion.Task.IsCompleted || showRequested) return;
                showRequested = true;
                try
                {
                    ad.ShowAd();
                }
                catch (Exception exception)
                {
                    completion.Fail(ServiceError.Unknown, "LevelPlay rewarded show failed: " + exception.Message);
                }
            };
            onLoadFailed = (LevelPlayAdError error) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=ad_load_failed native_error_code=" + error.ErrorCode);
#endif
                completion.Fail(ServiceError.Unknown, "LevelPlay rewarded load failed: " + error);
            };
            onDisplayFailed = (LevelPlayAdInfo adInfo, LevelPlayAdError error) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=ad_display_failed native_error_code=" + error.ErrorCode);
#endif
                completion.Fail(ServiceError.Unknown, "LevelPlay rewarded display failed: " + error);
            };
            onRewarded = (LevelPlayAdInfo adInfo, LevelPlayReward reward) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=reward_received");
#endif
                completion.Reward();
            };
            onClosed = (LevelPlayAdInfo adInfo) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=ad_closed");
#endif
                completion.Close();
            };

            ad.OnAdLoaded += onLoaded;
            ad.OnAdLoadFailed += onLoadFailed;
            ad.OnAdDisplayFailed += onDisplayFailed;
            ad.OnAdRewarded += onRewarded;
            ad.OnAdClosed += onClosed;
            cancellationRegistration = cancellationToken.Register(completion.Cancel);

            try
            {
                if (!cancellationToken.IsCancellationRequested) ad.LoadAd();
                return await completion.Task;
            }
            catch (Exception exception)
            {
                return AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "LevelPlay rewarded load failed: " + exception.Message);
            }
            finally
            {
                cancellationRegistration.Dispose();
                ad.OnAdLoaded -= onLoaded;
                ad.OnAdLoadFailed -= onLoadFailed;
                ad.OnAdDisplayFailed -= onDisplayFailed;
                ad.OnAdRewarded -= onRewarded;
                ad.OnAdClosed -= onClosed;
                try { ad.DestroyAd(); }
                finally { ad.Dispose(); }
            }
        }

        private async Task<AdShowResult> ShowInterstitialAsync(AdPlacement placement, CancellationToken cancellationToken)
        {
            LevelPlayInterstitialAd ad = new LevelPlayInterstitialAd(placement.ProviderPlacementId);
            TaskCompletionSource<AdShowResult> completion = new TaskCompletionSource<AdShowResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            bool showRequested = false;
            Action<LevelPlayAdInfo> onLoaded = null;
            Action<LevelPlayAdError> onLoadFailed = null;
            Action<LevelPlayAdInfo, LevelPlayAdError> onDisplayFailed = null;
            Action<LevelPlayAdInfo> onClosed = null;
            CancellationTokenRegistration cancellationRegistration = default(CancellationTokenRegistration);

            onLoaded = (LevelPlayAdInfo adInfo) =>
            {
                if (cancellationToken.IsCancellationRequested || completion.Task.IsCompleted || showRequested) return;
                showRequested = true;
                try
                {
                    ad.ShowAd();
                }
                catch (Exception exception)
                {
                    completion.TrySetResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "LevelPlay interstitial show failed: " + exception.Message));
                }
            };
            onLoadFailed = (LevelPlayAdError error) => completion.TrySetResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "LevelPlay interstitial load failed: " + error));
            onDisplayFailed = (LevelPlayAdInfo adInfo, LevelPlayAdError error) => completion.TrySetResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "LevelPlay interstitial display failed: " + error));
            onClosed = (LevelPlayAdInfo adInfo) => completion.TrySetResult(AdShowResult.Shown(placement.CanonicalId));

            ad.OnAdLoaded += onLoaded;
            ad.OnAdLoadFailed += onLoadFailed;
            ad.OnAdDisplayFailed += onDisplayFailed;
            ad.OnAdClosed += onClosed;
            cancellationRegistration = cancellationToken.Register(() => completion.TrySetResult(AdShowResult.Failure(placement.CanonicalId, ServiceError.Cancelled, "LevelPlay interstitial show was cancelled.")));

            try
            {
                if (!cancellationToken.IsCancellationRequested) ad.LoadAd();
                return await completion.Task;
            }
            catch (Exception exception)
            {
                return AdShowResult.Failure(placement.CanonicalId, ServiceError.Unknown, "LevelPlay interstitial load failed: " + exception.Message);
            }
            finally
            {
                cancellationRegistration.Dispose();
                ad.OnAdLoaded -= onLoaded;
                ad.OnAdLoadFailed -= onLoadFailed;
                ad.OnAdDisplayFailed -= onDisplayFailed;
                ad.OnAdClosed -= onClosed;
                try { ad.DestroyAd(); }
                finally { ad.Dispose(); }
            }
        }

        private async Task<ServiceResult> InitializeSdkAsync(string appKey, int timeoutMilliseconds, CancellationToken cancellationToken)
        {
            TaskCompletionSource<ServiceResult> completion = new TaskCompletionSource<ServiceResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action<LevelPlayConfiguration> onInitializationSucceeded = null;
            Action<LevelPlayInitError> onInitializationFailed = null;
            onInitializationSucceeded = (LevelPlayConfiguration configuration) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=sdk_initialized");
                LevelPlaySdk.ValidateIntegration();
#endif
                completion.TrySetResult(ServiceResult.Success("LevelPlay initialized."));
            };
            onInitializationFailed = (LevelPlayInitError error) =>
            {
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=sdk_initialization_failed native_error_code=" + error.ErrorCode);
#endif
                completion.TrySetResult(ServiceResult.Failure(ServiceError.Unknown, "LevelPlay initialization failed: " + error));
            };
            LevelPlaySdk.OnInitSuccess += onInitializationSucceeded;
            LevelPlaySdk.OnInitFailed += onInitializationFailed;

            try
            {
                // Do not pass a player/user ID. Ads must remain independent of game Auth and use dashboard consent/configuration.
#if YOFA_ADS_PLAYBACK_TEST
                UnityEngine.Debug.Log("[YOFA_ADS_PLAYBACK_TEST] state=sdk_init_requested");
#endif
                LevelPlaySdk.Init(appKey);
                return await WaitForInitializationResultAsync(completion.Task, timeoutMilliseconds, cancellationToken);
            }
            finally
            {
                LevelPlaySdk.OnInitSuccess -= onInitializationSucceeded;
                LevelPlaySdk.OnInitFailed -= onInitializationFailed;
            }
        }

        private static async Task<ServiceResult> WaitForInitializationResultAsync(Task<ServiceResult> resultTask, int timeoutMilliseconds, CancellationToken cancellationToken)
        {
            Task timeoutTask = Task.Delay(timeoutMilliseconds, cancellationToken);
            Task completedTask = await Task.WhenAny(resultTask, timeoutTask);
            if (completedTask == resultTask) return await resultTask;
            if (cancellationToken.IsCancellationRequested) return ServiceResult.Failure(ServiceError.Cancelled, "LevelPlay initialization was cancelled.");
            return ServiceResult.Failure(ServiceError.TimedOut, "LevelPlay initialization timed out.");
        }

        private static bool TryReadPrivacyFlag(ProviderSettings settings, string key, out bool? value)
        {
            value = null;
            string configured;
            if (!settings.TryGetValue(key, out configured) || string.IsNullOrWhiteSpace(configured)) return true;
            bool parsed;
            if (!bool.TryParse(configured, out parsed)) return false;
            value = parsed;
            return true;
        }

        private static bool TryBeginSdkInitialization(string appKey, string privacyConfiguration, out ServiceResult result)
        {
            lock (SdkInitializationGate)
            {
                if (!string.IsNullOrWhiteSpace(_initializedAppKey))
                {
                    if (string.Equals(_initializedAppKey, appKey, StringComparison.Ordinal) && string.Equals(_initializedPrivacyConfiguration, privacyConfiguration, StringComparison.Ordinal))
                    {
                        result = ServiceResult.Success("LevelPlay is already initialized.");
                        return false;
                    }

                    result = ServiceResult.Failure(ServiceError.Configuration, "LevelPlay is already initialized with a different appKey or privacy configuration for this player session.");
                    return false;
                }

                if (_sdkInitializationInProgress)
                {
                    result = ServiceResult.Failure(ServiceError.Pending, "LevelPlay initialization is already in progress.");
                    return false;
                }

                _sdkInitializationInProgress = true;
                result = ServiceResult.Success();
                return true;
            }
        }

        private static void EndSdkInitialization(string appKey, string privacyConfiguration, ServiceResult result)
        {
            lock (SdkInitializationGate)
            {
                _sdkInitializationInProgress = false;
                if (result.Succeeded)
                {
                    _initializedAppKey = appKey;
                    _initializedPrivacyConfiguration = privacyConfiguration;
                }
            }
        }

    }

    public sealed class LevelPlayAdsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            AdsServices.RegisterProvider(AdsProviderType.LevelPlay, () => new LevelPlayAdsProvider());
        }
    }
}
