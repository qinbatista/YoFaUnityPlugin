using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    /// <summary>Shared lifecycle coordinator that discovers optional module contributions through Core.</summary>
    public sealed class YoFaGamesServicesSessionController
    {
        private static readonly YoFaGamesServicesSessionController _instance = new YoFaGamesServicesSessionController();
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);

        private YoFaGamesServicesSessionController()
        {
        }

        public static YoFaGamesServicesSessionController Instance => _instance;
        public event Action<ServiceResult> AdsInitializationCompleted;
        public event Action<ServiceResult> CrashReportingInitializationCompleted;
        public event Action<ServiceResult> RemoteConfigInitializationCompleted;
        public event Action<ServiceResult> ShutdownCompleted;

        public void InitializeAds()
        {
            RunInitialization(GameServiceModule.Ads);
        }

        public void InitializeCrashReporting()
        {
            RunInitialization(GameServiceModule.CrashReporting);
        }

        public void InitializeRemoteConfig()
        {
            RunInitialization(GameServiceModule.RemoteConfig);
        }

        /// <summary>Shuts down only the optional modules that are present in this package.</summary>
        public void Shutdown()
        {
            RunShutdown();
        }

        private async void RunInitialization(GameServiceModule module)
        {
            ServiceResult result;
            IYoFaGameServicesSessionParticipant participant;
            if (!YoFaGameServicesModuleRegistry.TryGetSessionParticipant(module, out participant) || !participant.SupportsInitialization)
            {
                result = ServiceResult.Failure(ServiceError.Disabled, module + " module is not installed or does not use session initialization.");
            }
            else
            {
                result = await RunInitializationAsync(participant);
            }

            Action<ServiceResult> listeners;
            switch (module)
            {
                case GameServiceModule.Ads:
                    listeners = AdsInitializationCompleted;
                    break;
                case GameServiceModule.CrashReporting:
                    listeners = CrashReportingInitializationCompleted;
                    break;
                case GameServiceModule.RemoteConfig:
                    listeners = RemoteConfigInitializationCompleted;
                    break;
                default:
                    throw new InvalidOperationException("Unsupported session initialization module " + module + ".");
            }

            Publish(listeners, result);
        }

        private async Task<ServiceResult> RunInitializationAsync(IYoFaGameServicesSessionParticipant participant)
        {
            ServiceResult result;
            try
            {
                await _lifecycleGate.WaitAsync();
                try
                {
                    result = await participant.InitializeAsync();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
            }
            catch (Exception exception)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, participant.Module + " initialization failed: " + exception.Message);
            }

            return result;
        }

        private async void RunShutdown()
        {
            ServiceResult result = ServiceResult.Success();
            try
            {
                await _lifecycleGate.WaitAsync();
                try
                {
                    IReadOnlyList<IYoFaGameServicesSessionParticipant> participants = YoFaGameServicesModuleRegistry.GetSessionParticipantsForShutdown();
                    foreach (IYoFaGameServicesSessionParticipant participant in participants) await participant.ShutdownAsync();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
            }
            catch (Exception exception)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, "Game services shutdown failed: " + exception.Message);
            }

            Publish(ShutdownCompleted, result);
        }

        private static void Publish(Action<ServiceResult> listeners, ServiceResult result)
        {
            if (listeners == null) return;
            try { listeners(result); } catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
        }
    }
}
