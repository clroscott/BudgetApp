using System.ComponentModel.DataAnnotations;

namespace BudgetApp.Application.Authentication;

public enum VerificationPurpose { Login, Enable, Disable, RecoveryCodes, ChangePassword, ChangeEmail, Administration, ManageMethods }
public sealed record VerificationProof(Guid ChallengeId, [param: Required, StringLength(100)] string Code, bool UseRecoveryCode = false,
    [param: StringLength(20000)] string? CredentialJson = null);
public sealed record VerificationChallenge(Guid ChallengeId, DateTimeOffset ExpiresAtUtc,
    DateTimeOffset ResendAtUtc, DateTimeOffset ChallengeExpiresAtUtc, bool Delivered,
    string Method = "Email", string[]? Methods = null, string Purpose = "Login");
public sealed record LoginVerificationStatus(bool EmailEnabled, int RecoveryCodesRemaining,
    bool Enabled = false, bool AuthenticatorEnabled = false, string PreferredMethod = "Email",
    string[]? Methods = null);
