using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices.UnityProvider;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting.Providers.UnityDiagnostics
{
    /// <summary>
    /// Unity Cloud Diagnostics adapter. Cloud Diagnostics captures the logged non-fatal
    /// exception after Unity Services has initialized the installation identifier.
    /// </summary>
    public sealed class UnityDiagnosticsProvider : CrashReportingServiceBase
    {
        private bool _previousCaptureExceptions;
        private bool _ownsCaptureExceptions;
        public override CrashReportingCapabilities Capabilities { get; } = new CrashReportingCapabilities(false, false);

        public override async Task<ServiceResult> InitializeAsync(CrashReportingConfig config, CancellationToken cancellationToken = default(CancellationToken))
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
                    return ServiceResult.Failure(ServiceError.Cancelled, "Unity Cloud Diagnostics initialization was cancelled.");
                }

                if (!_ownsCaptureExceptions)
                {
                    _previousCaptureExceptions = UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions;
                    _ownsCaptureExceptions = true;
                }
                UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions = true;
                Status = ServiceStatus.Ready;
                return ServiceResult.Success();
            }
            catch (Exception exception)
            {
                Status = ServiceStatus.Failed;
                return ServiceResult.Failure(ServiceError.Unknown, "Unity Cloud Diagnostics initialization failed: " + exception.Message);
            }
        }

        public override void Report(CrashReport report)
        {
            if (Status != ServiceStatus.Ready || report == null) return;

            string message = string.IsNullOrWhiteSpace(report.Message) ? "YoFaGameServices reported a non-fatal exception." : report.Message;
            if (!string.IsNullOrWhiteSpace(report.StackTrace)) message += "\nOriginal stack trace:\n" + report.StackTrace;

            // Unity Cloud Diagnostics documents Debug.LogException as the controlled
            // non-fatal path for validating exception ingestion.
            Debug.LogException(new Exception(message));
        }

        public override async Task ShutdownAsync()
        {
            if (_ownsCaptureExceptions && UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions)
                UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions = _previousCaptureExceptions;
            _ownsCaptureExceptions = false;
            await base.ShutdownAsync();
        }
    }

    public sealed class UnityDiagnosticsProviderRegistrar : IYoFaGameServicesProviderRegistrar
    {
        public void RegisterProviders()
        {
            CrashReportingServices.RegisterProvider(CrashReportingProviderType.UnityDiagnostics, () => new UnityDiagnosticsProvider());
        }
    }
}
