namespace YoFaUnityPlugin.YoFaGameServices
{
    /// <summary>
    /// Identifies both the operating-system family and the distribution channel.
    /// Gameplay never performs platform detection directly.
    /// </summary>
    public enum ServicePlatform
    {
        Editor,
        IOSAppStore,
        AndroidGooglePlay,
        AndroidAmazon,
        AndroidOther,
        WindowsSteam,
        MacSteam,
        LinuxSteam,
        WindowsStandalone,
        MacStandalone,
        LinuxStandalone,
        WebGL,
        Custom
    }

    public enum ServiceBuildTarget
    {
        Editor,
        IOS,
        Android,
        StandaloneWindows,
        StandaloneMac,
        StandaloneLinux,
        WebGL,
        Custom
    }

    public enum ServiceDistributionChannel
    {
        Default,
        AppleAppStore,
        GooglePlay,
        Amazon,
        Steam,
        Epic,
        Standalone,
        Other
    }
}
