namespace YoFaUnityPlugin.YoFaGameServices
{
    public enum ServiceError
    {
        None,
        NotInitialized,
        Configuration,
        ProviderUnavailable,
        UnsupportedPlatform,
        Cancelled,
        TimedOut,
        DuplicateOperation,
        Pending,
        Disabled,
        Unknown,
        /// <summary>The requested remote resource does not exist.</summary>
        NotFound
    }
}
