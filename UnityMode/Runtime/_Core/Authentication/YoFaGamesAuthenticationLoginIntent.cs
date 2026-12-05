namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    /// <summary>Preserve the current player by default; explicit platform sign-in intents require a cold session.</summary>
    public enum YoFaGamesAuthenticationLoginIntent
    {
        PreserveCurrentPlayer = 0,
        RecoverExistingAccount = 1,
        SignInOrCreateAccount = 2
    }
}
