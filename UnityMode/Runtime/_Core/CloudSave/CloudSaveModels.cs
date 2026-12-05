namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public sealed class CloudSaveMetadata
    {
        public string Hash { get; }
        public string Revision { get; }

        public CloudSaveMetadata(string hash, string revision)
        {
            Hash = hash;
            Revision = revision;
        }
    }

    public enum CloudSaveOperation
    {
        Save,
        Load,
        Delete
    }

    /// <summary>The one game-facing completion payload for every Cloud Save operation.</summary>
    public sealed class CloudSaveOperationResult
    {
        public CloudSaveOperation Operation { get; }
        public bool Succeeded { get; }
        public string SlotId { get; }
        public byte[] Data { get; }
        public CloudSaveMetadata Metadata { get; }
        public ServiceError Error { get; }
        public string Message { get; }

        private CloudSaveOperationResult(CloudSaveOperation operation, bool succeeded, string slotId, byte[] data, CloudSaveMetadata metadata, ServiceError error, string message)
        {
            Operation = operation;
            Succeeded = succeeded;
            SlotId = slotId ?? "";
            Data = data == null ? null : (byte[])data.Clone();
            Metadata = metadata;
            Error = error;
            Message = message ?? "";
        }

        public static CloudSaveOperationResult FromSave(string slotId, CloudSaveResult result)
        {
            return new CloudSaveOperationResult(CloudSaveOperation.Save, result.Succeeded, slotId, null, result.Metadata, result.Error, result.Message);
        }

        public static CloudSaveOperationResult FromLoad(string slotId, CloudLoadResult result)
        {
            return new CloudSaveOperationResult(CloudSaveOperation.Load, result.Succeeded, slotId, result.Data, result.Metadata, result.Error, result.Message);
        }

        public static CloudSaveOperationResult FromDelete(string slotId, CloudSaveResult result)
        {
            return new CloudSaveOperationResult(CloudSaveOperation.Delete, result.Succeeded, slotId, null, result.Metadata, result.Error, result.Message);
        }
    }

    public sealed class CloudSaveResult
    {
        public bool Succeeded { get; }
        public ServiceError Error { get; }
        public string Message { get; }
        public CloudSaveMetadata Metadata { get; }

        private CloudSaveResult(bool succeeded, ServiceError error, string message, CloudSaveMetadata metadata)
        {
            Succeeded = succeeded;
            Error = error;
            Message = message;
            Metadata = metadata;
        }

        public static CloudSaveResult Success(CloudSaveMetadata metadata)
        {
            return new CloudSaveResult(true, ServiceError.None, "", metadata);
        }

        public static CloudSaveResult Failure(ServiceError error, string message)
        {
            return new CloudSaveResult(false, error, message, null);
        }
    }

    public sealed class CloudLoadResult
    {
        public bool Succeeded { get; }
        public byte[] Data { get; }
        public CloudSaveMetadata Metadata { get; }
        public ServiceError Error { get; }
        public string Message { get; }

        private CloudLoadResult(bool succeeded, byte[] data, CloudSaveMetadata metadata, ServiceError error, string message)
        {
            Succeeded = succeeded;
            Data = data;
            Metadata = metadata;
            Error = error;
            Message = message;
        }

        public static CloudLoadResult Success(byte[] data, CloudSaveMetadata metadata)
        {
            return new CloudLoadResult(true, data, metadata, ServiceError.None, "");
        }

        public static CloudLoadResult Failure(ServiceError error, string message)
        {
            return new CloudLoadResult(false, null, null, error, message);
        }
    }
}
