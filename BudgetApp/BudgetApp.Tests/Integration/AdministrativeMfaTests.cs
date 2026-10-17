using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BudgetApp.Application.Authentication;
using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Data;
using BudgetApp.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetApp.Tests.Integration;

public sealed partial class ApplicationAdministrationTests
{
    [Fact]
    public async Task MfaAdminReads_ArePrivateNoStoreAndDeniedWithoutOperatorMfa()
    {
        using var h = new Harness(); using var admin = h.Client(); using var anonymous = h.Client();
        await h.Admin(admin, enroll: false); var (id, client) = await h.Target(); using var target = client;
        foreach (var path in new[] { "/api/admin/mfa/summary", $"/api/admin/accounts/{id}/mfa" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await target.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(path)).StatusCode);
        }
        await h.Enroll(admin);
        var response = await admin.GetAsync($"/api/admin/accounts/{id}/mfa"); response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        var details = (await response.Content.ReadFromJsonAsync<AdministrativeMfaAccount>())!;
        Assert.True(details.StatusAvailable); Assert.Empty(details.Methods); Assert.False(details.CanSendRecoveryEmail);
        Assert.Equal(0, await h.AuditCount()); // Reading never starts an action or emails anyone.
        using var scope = h.Host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
        db.ApplicationAdministratorGrants.Remove(await db.ApplicationAdministratorGrants.SingleAsync()); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/mfa/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/admin/accounts/{id}/mfa")).StatusCode);
    }

    [Fact]
    public async Task MfaOverview_CountsAllAccountsNotJustDirectoryPage_AndSupportsLegacyEmail()
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin);
        var (id, client) = await h.Target(mfa: true); using var target = client;
        for (var i = 0; i < 22; i++) await h.Seed(Guid.NewGuid(), $"extra-{i:D2}@example.test");
        var overview = (await admin.GetFromJsonAsync<AdministrativeMfaSummary>("/api/admin/mfa/summary"))!;
        Assert.Equal(24, overview.TotalAccounts); Assert.Equal(2, overview.EnabledAccounts);
        Assert.Equal(1, overview.AdministratorAccounts); Assert.Equal(1, overview.EnabledAdministratorAccounts);
        using var page = JsonDocument.Parse(await admin.GetStringAsync("/api/admin/users"));
        Assert.Equal(20, page.RootElement.GetProperty("items").GetArrayLength());
        var details = (await admin.GetFromJsonAsync<AdministrativeMfaAccount>($"/api/admin/accounts/{id}/mfa"))!;
        Assert.Equal(["Email"], details.Methods); Assert.Equal("Email", details.PreferredMethod);
        Assert.True(details.CanSendRecoveryEmail); Assert.True(details.RecoveryCodesAvailable);
        Assert.True((await admin.GetFromJsonAsync<AdministrativeAccount>($"/api/admin/accounts/{id}"))!.CanSendMfaRecoveryEmail);
        var own = (await admin.GetFromJsonAsync<AdministrativeMfaAccount>($"/api/admin/accounts/{h.AdminId}/mfa"))!;
        Assert.False(own.CanSendRecoveryEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/accounts/{Guid.NewGuid()}/mfa")).StatusCode);
    }

    [Fact]
    public async Task MfaDetails_ExposeOnlySafeStatus_AndCorruptSettingsDoNotRestoreEmailRecovery()
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin);
        var (id, client) = await h.Target(); using var target = client;
        var setup = await AddAuthenticator(h, target);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            var user = await db.Users.SingleAsync(x => x.Id == id);
            await scope.ServiceProvider.GetRequiredService<LoginVerificationService>().TrustBrowserAsync(id, user.SecurityStamp!, "Private browser name", default);
        }
        var emails = h.Sender.Messages.Count;
        var details = (await admin.GetFromJsonAsync<AdministrativeMfaAccount>($"/api/admin/accounts/{id}/mfa"))!;
        Assert.Equal(["Authenticator"], details.Methods); Assert.Equal("Authenticator", details.PreferredMethod);
        Assert.False(details.CanSendRecoveryEmail); Assert.True(details.RecoveryCodesAvailable);
        Assert.Equal(1, details.TrustedBrowserCount);
        var body = await admin.GetStringAsync($"/api/admin/accounts/{id}/mfa");
        foreach (var forbidden in new[] { setup.ManualKey, "Private browser name", "authenticatorSecret", "credentialId", "securityStamp", "passwordHash", "SecurityHistory", "otpauth:", "transactions", "budgets" })
            Assert.DoesNotContain(forbidden, body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(emails, h.Sender.Messages.Count);
        Assert.False((await admin.GetFromJsonAsync<AdministrativeAccount>($"/api/admin/accounts/{id}"))!.CanSendMfaRecoveryEmail);
        var recovery = await h.Request(admin, id, ApplicationAdministrationService.MfaRecovery);
        Assert.Equal(HttpStatusCode.BadRequest, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", recovery)).StatusCode);
        var revoke = await h.Request(admin, id, ApplicationAdministrationService.RevokeSessions);
        var challenge = await h.Prepare(admin, revoke);
        (await h.Complete(admin, revoke, h.Proof(challenge))).EnsureSuccessStatusCode();
        Assert.Equal(0, (await admin.GetFromJsonAsync<AdministrativeMfaAccount>($"/api/admin/accounts/{id}/mfa"))!.TrustedBrowserCount);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.UserTokens.SingleAsync(x => x.UserId == id && x.LoginProvider == "BudgetApp.LoginVerification" && x.Name == "Methods")).Value = "{bad";
            await db.SaveChangesAsync();
        }
        details = (await admin.GetFromJsonAsync<AdministrativeMfaAccount>($"/api/admin/accounts/{id}/mfa"))!;
        Assert.False(details.StatusAvailable); Assert.False(details.CanSendRecoveryEmail); Assert.Empty(details.Methods);
        Assert.False((await admin.GetFromJsonAsync<AdministrativeAccount>($"/api/admin/accounts/{id}"))!.CanSendMfaRecoveryEmail);
    }

    [Fact]
    public async Task AdminCanChooseAuthenticator_FreshProofRemainsActionBoundAndAudited()
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin, enroll: false);
        var setup = await AddAuthenticator(h, admin); h.Clock.Advance(31);
        var (id, client) = await h.Target(); using var target = client;
        var request = (await h.Request(admin, id, ApplicationAdministrationService.RevokeSessions)) with { VerificationMethod = "Authenticator" };
        var before = h.Sender.Messages.Count;
        var challenge = await h.Prepare(admin, request);
        Assert.Equal("Authenticator", challenge.Method); Assert.Equal("Administration", challenge.Purpose);
        Assert.Equal(before, h.Sender.Messages.Count);
        var proof = new VerificationProof(challenge.ChallengeId, Totp(h, setup));
        (await h.Complete(admin, request, proof)).EnsureSuccessStatusCode();
        Assert.Equal("Succeeded", (await h.Event(request.OperationId)).Outcome);
        Assert.Equal(HttpStatusCode.Unauthorized, (await target.GetAsync("/api/auth/me")).StatusCode);
        var invalid = request with { OperationId = Guid.NewGuid(), VerificationMethod = "Unknown" };
        Assert.Equal(HttpStatusCode.BadRequest, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", invalid)).StatusCode);
        var missing = (await h.Request(admin, id, ApplicationAdministrationService.RevokeSessions)) with { VerificationMethod = "Email" };
        Assert.Equal(HttpStatusCode.BadRequest, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", missing)).StatusCode);
    }

    [Fact]
    public async Task AdminPasskeyProof_UsesRealCryptoAndCannotAuthorizeAnotherAction()
    {
        using var h = new Harness(); using var admin = h.Client(); using var key = new VirtualPasskey();
        await h.Admin(admin); var (id, client) = await h.Target(); using var target = client;
        var security = await TestIdentity.Post(admin, "/api/auth/verification/challenge", new { purpose = "ManageMethods", currentPassword = TestIdentity.Password }); security.EnsureSuccessStatusCode();
        var proof = h.Proof((await security.Content.ReadFromJsonAsync<VerificationChallenge>())!);
        var enrollment = await TestIdentity.Post(admin, "/api/auth/mfa/passkeys/setup", new { currentPassword = TestIdentity.Password, proof }); enrollment.EnsureSuccessStatusCode();
        var setup = (await enrollment.Content.ReadFromJsonAsync<LoginVerificationService.PasskeySetup>())!;
        (await TestIdentity.Post(admin, "/api/auth/mfa/passkeys/confirm", new { setup.EnrollmentId, name = "Private named device", credentialJson = key.Attest(setup.OptionsJson) })).EnsureSuccessStatusCode();
        var details = await admin.GetStringAsync($"/api/admin/accounts/{h.AdminId}/mfa");
        Assert.Contains("\"passkeyCount\":1", details); Assert.DoesNotContain("Private named device", details); Assert.DoesNotContain(key.Id, details);
        var request = (await h.Request(admin, id, ApplicationAdministrationService.RevokeSessions)) with { VerificationMethod = "Passkey" };
        var challenge = await h.Prepare(admin, request);
        var options = await TestIdentity.Post(admin, "/api/auth/verification/passkey-options", new { challenge.ChallengeId, purpose = "Administration" }); options.EnsureSuccessStatusCode();
        var assertion = new VerificationProof(challenge.ChallengeId, "passkey", false, key.Assert(await options.Content.ReadAsStringAsync()));
        (await h.Complete(admin, request, assertion)).EnsureSuccessStatusCode();
        Assert.Equal("Succeeded", (await h.Event(request.OperationId)).Outcome);
        var other = (await h.Request(admin, id, ApplicationAdministrationService.RevokeSessions)) with { VerificationMethod = "Passkey", Reason = "Different audited support request." };
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Complete(admin, other, assertion)).StatusCode);
        Assert.Equal("VerificationFailed", (await h.Event(other.OperationId)).Outcome);
    }

    private static async Task<LoginVerificationService.AuthenticatorSetup> AddAuthenticator(Harness h, HttpClient client)
    {
        var response = await TestIdentity.Post(client, "/api/auth/mfa/authenticator/setup", new { currentPassword = TestIdentity.Password }); response.EnsureSuccessStatusCode();
        var setup = (await response.Content.ReadFromJsonAsync<LoginVerificationService.AuthenticatorSetup>())!;
        (await TestIdentity.Post(client, "/api/auth/mfa/authenticator/confirm", new { setup.EnrollmentId, code = Totp(h, setup) })).EnsureSuccessStatusCode();
        return setup;
    }
    private static string Totp(Harness h, LoginVerificationService.AuthenticatorSetup setup)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"; var bytes = new List<byte>(); var bits = 0; var buffer = 0;
        foreach (var c in setup.ManualKey) { buffer = (buffer << 5) | alphabet.IndexOf(c); bits += 5; if (bits >= 8) { bits -= 8; bytes.Add((byte)(buffer >> bits)); } }
        Span<byte> counter = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, h.Clock.GetUtcNow().ToUnixTimeSeconds() / 30);
        var hash = HMACSHA1.HashData(bytes.ToArray(), counter); var offset = hash[^1] & 15;
        return ((System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff) % 1000000).ToString("D6");
    }
}
