using System;
using System.Threading.Tasks;
using Unity.Services.Core;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices.UnityProvider
{
    /// <summary>Unity-provider-only Unity Services initialization shared by real Unity adapters.</summary>
    public static class YoFaGamesUnityProviderRuntime
    {
        private const string UnityServicesEnvironmentVariable = "YOFA_GAMESERVICES_ENVIRONMENT";
        // This is the same public initialization option written by Unity Services'
        // environment extension. Core and Configuration remain the only YoFa dependencies.
        private const string UnityServicesEnvironmentOptionKey = "com.unity.services.core.environment-name";
        private static readonly object InitializationGate = new object();
        private static Task<ServiceResult> _initializationTask;
        private static string _requestedEnvironmentName;

        /// <summary>Reuses one Unity Services initialization task without requiring authentication.</summary>
        public static Task<ServiceResult> InitializeAsync()
        {
            string environmentName;
            try
            {
                environmentName = ResolveEnvironmentName();
            }
            catch (Exception exception)
            {
                return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Unity Services environment configuration failed: " + exception.Message));
            }

            lock (InitializationGate)
            {
                if (_initializationTask != null && !string.Equals(_requestedEnvironmentName, environmentName, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(ServiceResult.Failure(ServiceError.Configuration, "Unity Services is already initialized for environment '" + _requestedEnvironmentName + "' and cannot switch to '" + environmentName + "' in the same process."));
                }

                _requestedEnvironmentName = environmentName;
                if (_initializationTask == null || (_initializationTask.IsCompleted && !_initializationTask.Result.Succeeded)) _initializationTask = InitializeCoreAsync(environmentName);
                return _initializationTask;
            }
        }

        private static async Task<ServiceResult> InitializeCoreAsync(string environmentName)
        {
            try
            {
                InitializationOptions options = new InitializationOptions();
                options.SetOption(UnityServicesEnvironmentOptionKey, environmentName);
                await UnityServices.InitializeAsync(options);

                Debug.Log("[YOFA_UNITY_SERVICES] state=initialized environment=" + environmentName);
                return ServiceResult.Success("Unity Services initialized for requested environment '" + environmentName + "'.");
            }
            catch (Exception exception)
            {
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Services initialization failed: " + exception.Message);
            }
        }

        private static string ResolveEnvironmentName()
        {
            string environmentName = YoFaGameServicesProjectConfiguration.LoadRequired().UnityEnvironmentName;
#if YOFA_GAMESERVICES_STAGE_TEST
            if (!string.Equals(environmentName, "stage", StringComparison.Ordinal)) throw new InvalidOperationException("YOFA_GAMESERVICES_STAGE_TEST requires the project configuration Environment to be Debug.");
#endif
            string requestedEnvironmentName = Environment.GetEnvironmentVariable(UnityServicesEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(requestedEnvironmentName) && !string.Equals(requestedEnvironmentName.Trim(), environmentName, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(UnityServicesEnvironmentVariable + " must match the project configuration environment '" + environmentName + "'.");
            return environmentName;
        }
    }
}
