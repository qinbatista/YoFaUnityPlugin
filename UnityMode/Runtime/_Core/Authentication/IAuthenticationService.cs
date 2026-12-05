using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices.Authentication
{
    public interface IAuthenticationService
    {
        Task<ServiceResult> LoginAsync();
        Task<ServiceResult> SignOutAsync();
    }

    public enum AuthenticationLoginStage
    {
        Unspecified, UnityInitialization, UnitySessionRestore, NativeAuthentication, NativeIdentityVerification,
        UnityIdentityRead, UnityAccountLink, UnityAccountSignIn, UnitySessionCapture
    }

    /// <summary>Safe diagnostic metadata for the ordinary LoginAsync operation on this provider instance.</summary>
    public interface IAuthenticationLoginDiagnostics
    {
        AuthenticationLoginStage LoginStage { get; }
        int? LoginProviderErrorCode { get; }
    }

    /// <summary>Optional destructive capability; the caller must confirm and remove its game-owned data first.</summary>
    public interface IAuthenticationAccountDeletionService
    {
        Task<ServiceResult> DeleteAccountAsync(string expectedUserId);
        Task<ServiceResult> ResumeExistingSessionAsync();
    }

    /// <summary>Optional provider capability. Recovery never creates an account or replaces cached player credentials.</summary>
    public interface IAuthenticationExistingAccountRecoveryService
    {
        Task<ServiceResult> RecoverExistingAccountAsync();
        int? RecoveryProviderErrorCode { get; }
    }

    /// <summary>Optional provider capability. Signs into a platform account or creates its player only from a cold session.</summary>
    public interface IAuthenticationPlatformAccountSignInService
    {
        Task<ServiceResult> SignInOrCreateAccountAsync();
        int? SignInProviderErrorCode { get; }
    }
}
