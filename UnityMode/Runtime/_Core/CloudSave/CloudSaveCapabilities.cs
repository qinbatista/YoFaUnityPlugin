namespace YoFaUnityPlugin.YoFaGameServices.CloudSave
{
    public sealed class CloudSaveCapabilities
    {
        public bool SupportsConflictMetadata { get; }
        public bool SupportsDelete { get; }

        public CloudSaveCapabilities(bool supportsConflictMetadata, bool supportsDelete)
        {
            SupportsConflictMetadata = supportsConflictMetadata;
            SupportsDelete = supportsDelete;
        }
    }
}
