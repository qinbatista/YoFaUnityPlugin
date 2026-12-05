namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    public enum AuthenticationProviderType
    {
        None,
        Fake,
        UnityAuthentication,
        Unity = UnityAuthentication,
        AppleGameCenter,
        AppleSignIn,
        GooglePlayGames,
        Steam,
        Custom
    }
}
