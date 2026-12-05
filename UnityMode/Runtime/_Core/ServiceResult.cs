using System.Collections.Generic;

namespace YoFaUnityPlugin.YoFaGameServices
{
    public struct ServiceResult
    {
        public bool Succeeded { get; }
        public ServiceError Error { get; }
        public string Message { get; }

        private ServiceResult(bool succeeded, ServiceError error, string message)
        {
            Succeeded = succeeded;
            Error = error;
            Message = message;
        }

        public static ServiceResult Success(string message = "")
        {
            return new ServiceResult(true, ServiceError.None, message);
        }

        public static ServiceResult Failure(ServiceError error, string message)
        {
            return new ServiceResult(false, error, message);
        }

        public static ServiceResult Combine(IEnumerable<ServiceResult> results, string successMessage = "")
        {
            if (results == null) return Success(successMessage);

            foreach (ServiceResult result in results)
            {
                if (!result.Succeeded) return result;
            }

            return Success(successMessage);
        }

        public override string ToString()
        {
            return Succeeded ? "Success: " + Message : Error + ": " + Message;
        }
    }
}
