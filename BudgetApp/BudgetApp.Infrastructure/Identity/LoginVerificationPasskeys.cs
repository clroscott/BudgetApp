using System.Data;
using BudgetApp.Application.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BudgetApp.Infrastructure.Identity;

public sealed partial class LoginVerificationService
{
    private sealed record PasskeyEnrollment(Guid Id, string Stamp, string State, DateTimeOffset ExpiresAt, string BindingHash);
    public sealed record PasskeySetup(Guid EnrollmentId, string OptionsJson);

    public async Task<PasskeySummary[]> PasskeyListAsync(ApplicationUser user) => (await users.GetPasskeysAsync(user))
        .Select(key => new PasskeySummary(Convert.ToBase64String(key.CredentialId), key.Name ?? "Passkey", key.CreatedAt)).ToArray();

    public async Task<PasskeySetup> BeginPasskeyAsync(Guid id, string password, VerificationProof? proof, string binding, HttpContext http, CancellationToken ct)
    {
        PasskeySetup? result = null;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LockUserAsync(id, ct) ?? throw Unavailable();
        // MFA must already be on: secure onboarding/recovery exists before adding a hardware credential.
        if (!user.TwoFactorEnabled || (await users.GetPasskeysAsync(user)).Count >= 10) throw new VerificationException("Enable MFA first and keep at most ten passkeys per account.");
        if (await MethodAuthorizationAsync(user, password, proof, ct))
        {
            var options = await passkeys.MakeCreationOptionsAsync(new() { Id = user.Id.ToString(), Name = user.Email!, DisplayName = "MC Budget" }, http);
            if (options.AttestationState is null) throw Unavailable();
            var state = new PasskeyEnrollment(Guid.NewGuid(), user.SecurityStamp!, options.AttestationState, clock.GetUtcNow().AddMinutes(5), TrustHash(binding));
            await StoreAsync(id, "PasskeyEnrollment", state, ct); result = new(state.Id, options.CreationOptionsJson);
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return result ?? throw Unavailable();
    }
    public async Task<ApplicationUser> ConfirmPasskeyAsync(Guid id, Guid enrollmentId, string name, string credentialJson, string binding, HttpContext http, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80 || credentialJson.Length > 20000) throw Unavailable();
        ApplicationUser user; bool accepted = false;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            user = await LockUserAsync(id, ct) ?? throw Unavailable();
            var token = await TokenAsync(id, "PasskeyEnrollment", ct); var state = Read<PasskeyEnrollment>(token?.Value);
            if (state is null || state.Id != enrollmentId || !FixedEquals(state.BindingHash, TrustHash(binding)) || state.Stamp != user.SecurityStamp || clock.GetUtcNow() >= state.ExpiresAt ||
                !user.TwoFactorEnabled || await users.IsLockedOutAsync(user) || (await users.GetPasskeysAsync(user)).Count >= 10) throw Unavailable();
            // Server-side state is discarded on every verification attempt, not just deletion of a client cookie.
            db.UserTokens.Remove(token!);
            var result = await passkeys.PerformAttestationAsync(new() { HttpContext = http, CredentialJson = credentialJson, AttestationState = state.State });
            accepted = result.Succeeded && result.UserEntity.Id == user.Id.ToString() && result.Passkey.IsUserVerified;
            if (accepted)
            {
                // The global credential primary key rejects cross-user/duplicate registration.
                if (await users.FindByPasskeyIdAsync(result.Passkey!.CredentialId) is not null) accepted = false;
                else
                {
                    result.Passkey.Name = name.Trim(); Ensure(await users.AddOrUpdatePasskeyAsync(user, result.Passkey));
                    await ChangedMethodsLockedAsync(user, "PasskeyAdded", ct);
                }
            }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        if (!accepted) throw Unavailable();
        await NotifyMethodChangeAsync(user, "A passkey/security key was added to your account.", ct); return user;
    }
    public async Task<string> PasskeyOptionsAsync(Guid id, Guid challengeId, VerificationPurpose purpose, HttpContext http, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LockUserAsync(id, ct); var token = await TokenAsync(id, purpose.ToString(), ct); var state = Read<Challenge>(token?.Value);
        if (!Valid(user, state, challengeId, purpose) || state!.Method != "Passkey" || await users.IsLockedOutAsync(user!)) throw Unavailable();
        CheckLimits(await GetLimits(id, ct), clock.GetUtcNow(), false);
        var options = await passkeys.MakeRequestOptionsAsync(user, http);
        if (options.AssertionState is null) throw Unavailable();
        token!.Value = System.Text.Json.JsonSerializer.Serialize(state with { AssertionState = options.AssertionState });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return options.RequestOptionsJson;
    }
}
