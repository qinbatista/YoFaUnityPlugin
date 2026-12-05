using System;
using System.Threading.Tasks;
using YoFaUnityPlugin.YoFaGameServices;
using YoFaUnityPlugin.YoFaGameServices.CrashReporting;

namespace YoFaUnityPlugin
{
    /// <summary>Feature-owned Crash Reporting controller that initializes and releases its provider around each report.</summary>
    public sealed class YoFaGamesCrashReportingController
    {
        private static readonly YoFaGamesCrashReportingController _instance = new YoFaGamesCrashReportingController();
        private bool _isInitialized;
        private bool _isReporting;

        private YoFaGamesCrashReportingController()
        {
        }

        public static YoFaGamesCrashReportingController Instance => _instance;
        public bool IsInitialized => _isInitialized;
        public event Action<ServiceResult> ReportCompleted;

        internal async Task<ServiceResult> InitializeProvider()
        {
            if (_isInitialized) return ServiceResult.Success("Crash Reporting is already initialized.");
            ServiceResult result = await YoFaGameServicesCrashReportingContributor.InitializeProvider();
            _isInitialized = result.Succeeded;
            return result;
        }

        internal async Task ShutdownProvider()
        {
            _isInitialized = false;
            await CrashReportingServices.ShutdownAsync();
        }

        public void Report(Exception exception)
        {
            RunReport(exception);
        }

        private async void RunReport(Exception exception)
        {
            if (_isReporting)
            {
                PublishReportCompleted(ServiceResult.Failure(ServiceError.DuplicateOperation, "A Crash Reporting operation is already in progress."));
                return;
            }

            if (exception == null)
            {
                PublishReportCompleted(ServiceResult.Failure(ServiceError.Configuration, "An exception is required."));
                return;
            }

            _isReporting = true;
            ServiceResult result;
            try
            {
                ServiceResult initializationResult = await InitializeProvider();
                if (!initializationResult.Succeeded) result = initializationResult;
                else
                {
                    CrashReportingServices.Default.Report(CrashReport.FromException(exception));
                    result = ServiceResult.Success();
                }
            }
            catch (Exception reportException)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, "Crash Reporting failed: " + reportException.Message);
            }

            try
            {
                await ShutdownProvider();
            }
            catch (Exception releaseException)
            {
                result = ServiceResult.Failure(ServiceError.Unknown, "Crash Reporting provider release failed: " + releaseException.Message);
            }
            finally
            {
                _isReporting = false;
            }

            PublishReportCompleted(result);
        }

        private void PublishReportCompleted(ServiceResult result)
        {
            Action<ServiceResult> listeners = ReportCompleted;
            if (listeners == null) return;
            try { listeners(result); } catch (Exception listenerException) { UnityEngine.Debug.LogException(listenerException); }
        }
    }
}
