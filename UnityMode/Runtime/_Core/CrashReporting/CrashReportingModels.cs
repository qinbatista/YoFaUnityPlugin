using System;

namespace YoFaUnityPlugin.YoFaGameServices.CrashReporting
{
    public sealed class CrashReport
    {
        public string Message { get; }
        public string StackTrace { get; }
        public bool IsException { get; }

        public CrashReport(string message, string stackTrace, bool isException)
        {
            Message = message;
            StackTrace = stackTrace;
            IsException = isException;
        }

        public static CrashReport FromException(Exception exception)
        {
            return new CrashReport(exception == null ? "Unknown exception" : exception.Message, exception == null ? "" : exception.StackTrace, true);
        }
    }
}
