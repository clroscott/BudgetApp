using System.Data;
using System.Security.Cryptography;
using System.Text;
using BudgetApp.Application.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BudgetApp.Infrastructure.Identity;

public sealed partial class LoginVerificationService
{
    private sealed record MethodSettings(bool EmailEnabled, string? AuthenticatorSecret, string Preferred, long LastAuthenticatorStep = -1);
    private sealed record Enrollment(Guid Id, string Stamp, string ProtectedSecret, DateTimeOffset ExpiresAt, string BindingHash);
    public sealed record AuthenticatorSetup(Guid EnrollmentId, string ManualKey, string Uri, DateTimeOffset ExpiresAtUtc);
    public sealed record SecurityEvent(Guid Id, string Action, DateTimeOffset OccurredAtUtc);
    public sealed record PasskeySummary(string Id, string Name, DateTimeOffset CreatedAtUtc);

    private async Task<MethodSettings> SettingsAsync(ApplicationUser user, CancellationToken ct)
    {
        var token = await TokenAsync(user.Id, "Methods", ct);
        // Absence identifies a legacy email-only enrollment. Corrupt newer settings
        // must not silently re-enable a weaker email fallback.
        return token is null ? new(user.TwoFactorEnabled, null, "Email") : Read<MethodSettings>(token.Value) ?? throw Unavailable();
    }
    public async Task<bool> EmailMethodEnabledAsync(ApplicationUser user, CancellationToken ct) => (await SettingsAsync(user, ct)).EmailEnabled;

    private async Task<string[]> MethodsAsync(ApplicationUser user, MethodSettings settings, CancellationToken ct)
    {
        var result = new List<string>();
        if (settings.EmailEnabled) result.Add("Email");
        if (settings.AuthenticatorSecret is not null) result.Add("Authenticator");
        if ((await users.GetPasskeysAsync(user)).Count > 0) result.Add("Passkey");
        return result.ToArray();
    }

    private async Task RecordSecurityAsync(Guid id, string action, CancellationToken ct)
    {
        var previous = Read<SecurityEvent[]>((await TokenAsync(id, "SecurityHistory", ct))?.Value) ?? [];
        var now = clock.GetUtcNow();
        await StoreAsync(id, "SecurityHistory", new[] { new SecurityEvent(Guid.NewGuid(), action, now) }
            .Concat(previous.Where(x => x.OccurredAtUtc > now.AddDays(-90))).Take(50).ToArray(), ct);
        logger.LogInformation("Account security event {Action} for user {UserId}", action, id);
    }
    public async Task<SecurityEvent[]> SecurityHistoryAsync(Guid userId, CancellationToken ct) =>
        (Read<SecurityEvent[]>((await TokenAsync(userId, "SecurityHistory", ct))?.Value) ?? [])
            .Where(x => x.OccurredAtUtc > clock.GetUtcNow().AddDays(-90)).ToArray();

    // Failed proofs must persist their account-wide counters even when the method write is rejected.
    private async Task<bool> MethodAuthorizationAsync(ApplicationUser user, string password, VerificationProof? proof, CancellationToken ct)
    {
        if (!user.EmailConfirmed || await users.IsLockedOutAsync(user)) throw Unavailable();
        if (!await users.CheckPasswordAsync(user, password)) { Ensure(await users.AccessFailedAsync(user)); return false; }
        return !user.TwoFactorEnabled || await ConsumeLockedAsync(user, VerificationPurpose.ManageMethods, proof, ct);
    }

    public async Task<AuthenticatorSetup> BeginAuthenticatorAsync(Guid id, string password, VerificationProof? proof, string binding, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LockUserAsync(id, ct) ?? throw Unavailable();
        var settings = await SettingsAsync(user, ct);
        if (settings.AuthenticatorSecret is not null) throw new VerificationException("An authenticator is already enrolled. Remove it with fresh verification before replacing it.");
        var authorized = await MethodAuthorizationAsync(user, password, proof, ct);
        AuthenticatorSetup? result = null;
        if (authorized)
        {
            var secret = RandomNumberGenerator.GetBytes(20);
            var state = new Enrollment(Guid.NewGuid(), user.SecurityStamp!, authenticatorProtector.Protect(Convert.ToBase64String(secret)), clock.GetUtcNow().AddMinutes(10), TrustHash(binding));
            await StoreAsync(id, "AuthenticatorEnrollment", state, ct);
            var key = Base32(secret);
            var label = Uri.EscapeDataString($"MC Budget:{user.Email}");
            result = new(state.Id, key, $"otpauth://totp/{label}?secret={key}&issuer=MC%20Budget&algorithm=SHA1&digits=6&period=30", state.ExpiresAt);
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return result ?? throw Unavailable();
    }

    public async Task<(ApplicationUser User, string[]? Codes)> ConfirmAuthenticatorAsync(Guid id, Guid enrollmentId, string code, string binding, CancellationToken ct)
    {
        ApplicationUser user; string[]? codes = null;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            user = await LockUserAsync(id, ct) ?? throw Unavailable();
            var enrollment = await TokenAsync(id, "AuthenticatorEnrollment", ct);
            var state = Read<Enrollment>(enrollment?.Value);
            var settings = await SettingsAsync(user, ct);
            if (state is null || state.Id != enrollmentId || !FixedEquals(state.BindingHash, TrustHash(binding)) || state.Stamp != user.SecurityStamp || clock.GetUtcNow() >= state.ExpiresAt ||
                settings.AuthenticatorSecret is not null || await users.IsLockedOutAsync(user)) throw Unavailable();
            var limits = await GetLimits(id, ct); CheckLimits(limits, clock.GetUtcNow(), false);
            var step = MatchAuthenticator(state.ProtectedSecret, code);
            if (step is null)
            {
                await FailedAttemptAsync(user, limits, ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); throw Unavailable();
            }
            await StoreAsync(id, "Methods", settings with { AuthenticatorSecret = state.ProtectedSecret, Preferred = "Authenticator", LastAuthenticatorStep = step.Value }, ct);
            await StoreAsync(id, Limits, limits with { Failures = 0, WindowStartedAt = clock.GetUtcNow() }, ct);
            db.UserTokens.Remove(enrollment!);
            if (!user.TwoFactorEnabled) codes = await NewRecoveryCodesAsync(id, ct);
            user.TwoFactorEnabled = true;
            await ChangedMethodsLockedAsync(user, "AuthenticatorAdded", ct);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        await NotifyMethodChangeAsync(user, "An authenticator app was added to your account.", ct);
        return (user, codes);
    }

    public async Task<ApplicationUser> ChangeMethodAsync(Guid id, string password, VerificationProof proof, string action, string method, string? credentialId, CancellationToken ct, string? name = null)
    {
        // Canonical server-owned commands, not request strings, reach mutations,
        // notifications and audit logs. Unknown values fail before proof consumption.
        action = action switch { "Prefer" => "Prefer", "Remove" => "Remove", "AddEmail" => "AddEmail", "Rename" => "Rename", _ => throw Unavailable() };
        method = method switch { "Email" => "Email", "Authenticator" => "Authenticator", "Passkey" => "Passkey", _ => throw Unavailable() };
        if (action == "Rename" && (method != "Passkey" || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)) throw Unavailable();
        ApplicationUser user; bool authorized;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            user = await LockUserAsync(id, ct) ?? throw Unavailable();
            var settings = await SettingsAsync(user, ct); var methods = await MethodsAsync(user, settings, ct);
            // This endpoint never disables MFA or removes the final factor. Whole-MFA Disable owns its owner safeguard.
            if (!user.TwoFactorEnabled || action != "AddEmail" && !methods.Contains(method) || action == "AddEmail" && (method != "Email" || settings.EmailEnabled)) throw Unavailable();
            var keys = method == "Passkey" ? await users.GetPasskeysAsync(user) : [];
            var key = keys.FirstOrDefault(k => Convert.ToBase64String(k.CredentialId) == credentialId);
            if (action == "Rename" && key is null) throw Unavailable();
            if (action == "Remove" && (method == "Passkey" && key is null || methods.Length == 1 && (method != "Passkey" || keys.Count <= 1)))
                throw new VerificationException("Keep at least one sign-in method. To remove the final method, use Turn off MFA with fresh verification.");
            authorized = await MethodAuthorizationAsync(user, password, proof, ct);
            if (authorized)
            {
                if (action == "Rename") { key!.Name = name!.Trim(); Ensure(await users.AddOrUpdatePasskeyAsync(user, key)); }
                else if (action == "Prefer") settings = settings with { Preferred = method };
                else if (action == "AddEmail") settings = settings with { EmailEnabled = true };
                else if (method == "Email") settings = settings with { EmailEnabled = false };
                else if (method == "Authenticator") settings = settings with { AuthenticatorSecret = null, LastAuthenticatorStep = -1 };
                else Ensure(await users.RemovePasskeyAsync(user, key!.CredentialId));
                // Preserve the consumed TOTP replay watermark if fresh proof used the authenticator.
                var consumed = await SettingsAsync(user, ct);
                if (settings.AuthenticatorSecret is not null) settings = settings with { LastAuthenticatorStep = consumed.LastAuthenticatorStep };
                await StoreAsync(id, "Methods", settings, ct);
                var remaining = await MethodsAsync(user, settings, ct);
                if (!remaining.Contains(settings.Preferred)) await StoreAsync(id, "Methods", settings with { Preferred = remaining[0] }, ct);
                await ChangedMethodsLockedAsync(user, $"{method}{action}", ct);
            }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        if (!authorized) throw Unavailable();
        await NotifyMethodChangeAsync(user, $"Your {method} sign-in method settings changed ({action}).", ct);
        return user;
    }

    private async Task ChangedMethodsLockedAsync(ApplicationUser user, string action, CancellationToken ct)
    {
        Ensure(await users.UpdateSecurityStampAsync(user));
        await RemoveChallengesAsync(user.Id, ct);
        var enrollment = await TokenAsync(user.Id, "AuthenticatorEnrollment", ct);
        if (enrollment is not null) db.UserTokens.Remove(enrollment);
        await StoreAsync(user.Id, "TrustedBrowsers", Array.Empty<TrustedBrowser>(), ct);
        await RecordSecurityAsync(user.Id, action, ct);
    }
    private Task NotifyMethodChangeAsync(ApplicationUser user, string message, CancellationToken ct) =>
        email.SendAsync(templates.CreateAdministrativeSecurityNotice(user.Email!, message + " If you did not make this change, secure your account and contact the installation owner."), ct);
    private async Task<string[]> NewRecoveryCodesAsync(Guid id, CancellationToken ct)
    {
        var codes = Enumerable.Range(0, 10).Select(_ => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)))
            .Select(code => string.Join('-', code.Chunk(8).Select(chars => new string(chars)))).ToArray();
        await StoreAsync(id, Recovery, codes.Select(HashRecovery).ToArray(), ct); return codes;
    }
    private async Task<bool> ConsumeAuthenticatorAsync(ApplicationUser user, string code, CancellationToken ct)
    {
        var settings = await SettingsAsync(user, ct);
        var step = settings.AuthenticatorSecret is null ? null : MatchAuthenticator(settings.AuthenticatorSecret, code);
        if (step is null || step <= settings.LastAuthenticatorStep) return false;
        await StoreAsync(user.Id, "Methods", settings with { LastAuthenticatorStep = step.Value }, ct); return true;
    }
    private long? MatchAuthenticator(string protectedSecret, string code)
    {
        if (code.Length != 6 || code.Any(c => c is < '0' or > '9')) return null;
        try
        {
            var secret = Convert.FromBase64String(authenticatorProtector.Unprotect(protectedSecret));
            var now = clock.GetUtcNow().ToUnixTimeSeconds() / 30;
            foreach (var offset in new[] { 0L, -1L, 1L }) if (FixedEquals(AuthenticatorCode(secret, now + offset), code)) return now + offset;
        }
        catch (Exception error) when (error is CryptographicException or FormatException) { }
        return null;
    }
    // RFC 6238/HOTP dynamic truncation. Standard 30-second SHA-1 / six-digit app profile.
    internal static string AuthenticatorCode(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(secret, counter); var offset = hash[^1] & 15;
        var value = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff;
        return (value % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
    private static string Base32(byte[] secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new StringBuilder(); var bits = 0; var buffer = 0;
        foreach (var b in secret) { buffer = (buffer << 8) | b; bits += 8; while (bits >= 5) { bits -= 5; result.Append(alphabet[(buffer >> bits) & 31]); } }
        if (bits > 0) result.Append(alphabet[(buffer << (5 - bits)) & 31]); return result.ToString();
    }
    private async Task FailedAttemptAsync(ApplicationUser user, AttemptLimits limits, CancellationToken ct)
    {
        limits = limits with { Failures = limits.Failures + 1 }; await StoreAsync(user.Id, Limits, limits, ct);
        if (limits.Failures >= AttemptLimit) { Ensure(await users.SetLockoutEndDateAsync(user, clock.GetUtcNow() + AttemptWindow)); await RemoveChallengesAsync(user.Id, ct); }
    }
}
