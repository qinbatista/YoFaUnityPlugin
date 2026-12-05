namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    /// <summary>Authentication provider selected by the game-facing facade.</summary>
    public enum YoFaGamesAuthenticationProvider
    {
        Unity
    }

    /// <summary>Login platform/method used by the Unity provider.</summary>
    public enum YoFaGamesAuthenticationPlatform
    {
        Anonymous,
        AppleGameCenter,
        GooglePlayGames
    }
}
