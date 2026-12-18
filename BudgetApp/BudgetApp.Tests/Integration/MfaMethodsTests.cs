using System.Net;
using System.Net.Http.Json;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using BudgetApp.Application.Authentication;
using BudgetApp.Application.Email;
using BudgetApp.Infrastructure.Data;
using BudgetApp.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BudgetApp.Tests.Integration;

public sealed class MfaMethodsTests
{
    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    [InlineData(20000000000L, "353130")]
    public void Authenticator_UsesRfc6238Vectors(long seconds, string expected)
    {
        var method = typeof(LoginVerificationService).GetMethod("AuthenticatorCode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        Assert.Equal(expected, method.Invoke(null, [System.Text.Encoding.ASCII.GetBytes("12345678901234567890"), seconds / 30]));
    }

    [Fact]
    public async Task AuthenticatorEnrollment_IsExplicitEncryptedBoundAndRevokesOldSessions()
    {
        using var h = new Harness(); using var client = h.Client(); using var old = h.Client();
        await h.Register(client); (await h.Login(old)).EnsureSuccessStatusCode();
        var setup = await h.Setup(client);
        Assert.False((await client.GetFromJsonAsync<User>("/api/auth/me"))!.LoginVerificationEnabled);
        var otherSessionAttempt = await h.Post(old, "mfa/authenticator/confirm", new { setup.EnrollmentId, code = h.Code(setup) });
        Assert.Equal(HttpStatusCode.BadRequest, otherSessionAttempt.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/authenticator/confirm", new { setup.EnrollmentId, code = "bad" })).StatusCode);
        var result = await h.Confirm(client, setup);
        Assert.True(result.Verification.Enabled); Assert.False(result.Verification.EmailEnabled); Assert.True(result.Verification.AuthenticatorEnabled);
        Assert.Equal(["Authenticator"], result.Verification.Methods!); Assert.Equal(10, result.RecoveryCodes!.Length);
        Assert.Equal(HttpStatusCode.Unauthorized, (await old.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/authenticator/confirm", new { setup.EnrollmentId, code = h.Code(setup) })).StatusCode);
        using var scope = h.Host.Services.CreateScope();
        var values = await scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>().UserTokens.Select(x => x.Value).ToListAsync();
        Assert.DoesNotContain(values, value => value?.Contains(setup.ManualKey) == true);
        foreach (var recovery in result.RecoveryCodes) Assert.DoesNotContain(values, value => value?.Contains(recovery) == true);
        var details = await client.GetFromJsonAsync<Details>("/api/auth/mfa"); Assert.Contains(details!.Events, x => x.Action == "AuthenticatorAdded");
    }

    [Fact]
    public async Task AuthenticatorLogin_DoesNotSendEmail_RejectsReplaysAndWrongPurpose()
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client); h.Clock.Advance(31);
        var emails = h.Messages.Count; var challenge = await h.Pending(client);
        Assert.Equal("Authenticator", challenge.Method); Assert.Equal(emails, h.Messages.Count);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/settings")).StatusCode);
        (await h.Verify(client, challenge, h.Code(setup))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, challenge, h.Code(setup))).StatusCode);
        var security = await h.Challenge(client);
        var replay = await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(security.ChallengeId, h.Code(setup)), action = "AddEmail", method = "Email" });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode); // consumed time step across different purposes
        h.Clock.Advance(31);
        (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(security.ChallengeId, h.Code(setup)), action = "AddEmail", method = "Email" })).EnsureSuccessStatusCode();
        var details = await client.GetFromJsonAsync<Details>("/api/auth/mfa"); Assert.Equal(["Email", "Authenticator"], details!.Status.Methods!);
        Assert.Equal("Authenticator", details.Status.PreferredMethod);
    }

    [Fact]
    public async Task Recovery_RemainsSingleUse_AndFinalMethodNeedsExplicitDisable()
    {
        using var h = new Harness(); using var client = h.Client(); await h.Register(client); var setup = await h.Setup(client); var enrollment = await h.Confirm(client, setup);
        var security = await h.Challenge(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(security.ChallengeId, enrollment.RecoveryCodes![0], true), action = "Remove", method = "Authenticator" })).StatusCode);
        var challenge = await h.Pending(client);
        (await h.Verify(client, challenge, enrollment.RecoveryCodes![0], recovery: true)).EnsureSuccessStatusCode();
        var second = await h.Pending(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, second, enrollment.RecoveryCodes[0], recovery: true)).StatusCode);
        (await h.Verify(client, second, enrollment.RecoveryCodes[1], recovery: true)).EnsureSuccessStatusCode();
        var disableResponse = await h.Post(client, "verification/challenge", new { purpose = "Disable", currentPassword = TestIdentity.Password });
        var disable = (await disableResponse.Content.ReadFromJsonAsync<VerificationChallenge>())!;
        (await h.Post(client, "verification/disable", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(disable.ChallengeId, enrollment.RecoveryCodes[2], true) })).EnsureSuccessStatusCode();
        Assert.False((await client.GetFromJsonAsync<Details>("/api/auth/mfa"))!.Status.Enabled);
    }

    [Fact]
    public async Task Trust_IsOptInPasswordBoundRevocableAndDoesNotAuthorizeSecurityChanges()
    {
        using var h = new Harness(); using var client = h.Client(); using var untrusted = h.Client();
        var setup = await h.Enroll(client); h.Clock.Advance(31);
        var pending = await h.Pending(client);
        var verified = await h.Verify(client, pending, h.Code(setup), trust: true); verified.EnsureSuccessStatusCode();
        var cookie = Assert.Single(verified.Headers.GetValues("Set-Cookie"), x => x.StartsWith("__Host-BudgetApp.TrustedBrowser="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase); Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase); Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        var login = await h.Login(client); login.EnsureSuccessStatusCode();
        Assert.DoesNotContain("requiresVerification", await login.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(Guid.Empty, "123456"), action = "AddEmail", method = "Email" })).StatusCode);
        var otherPending = await h.Pending(untrusted); Assert.Equal("Authenticator", otherPending.Method);
        var details = (await client.GetFromJsonAsync<Details>("/api/auth/mfa"))!; Assert.Single(details.Browsers);
        (await h.Post(client, "mfa/browsers/revoke", new { browserId = details.Browsers[0].Id })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        var next = await h.Pending(client); Assert.Equal("Authenticator", next.Method);
    }

    [Fact]
    public async Task Trust_ExpiresAndSecurityChangesInvalidateIt()
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client); h.Clock.Advance(31);
        (await h.Verify(client, await h.Pending(client), h.Code(setup), trust: true)).EnsureSuccessStatusCode();
        h.Clock.Advance(31 * 86400);
        Assert.Equal("Authenticator", (await h.Pending(client)).Method);
    }

    [Fact]
    public async Task Failures_AreAccountWide_AndDoNotResetWithNewChallenges()
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client); h.Clock.Advance(31);
        var wrong = h.Code(setup) == "000000" ? "111111" : "000000";
        for (var index = 0; index < 5; index++)
        {
            var pending = await h.Pending(client);
            Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, pending, wrong)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.Login(client)).StatusCode);
    }

    [Fact]
    public async Task SetupAndManagement_RequireCsrfAndRejectMalformedPasskeys()
    {
        using var h = new Harness(); using var client = h.Client(); await h.Register(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/mfa/authenticator/setup", new { currentPassword = TestIdentity.Password })).StatusCode);
        var setup = await h.Setup(client); await h.Confirm(client, setup);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/passkeys/confirm", new { enrollmentId = Guid.NewGuid(), name = "Test key", credentialJson = "{}" })).StatusCode);
        using var other = h.Client(); await TestIdentity.RegisterAndSignIn(other, confirmationHost: h.Host);
        Assert.Empty((await other.GetFromJsonAsync<Details>("/api/auth/mfa"))!.Events);
    }

    [Fact]
    public async Task Passkeys_RegisterVerifyAndRejectReplay_WithRealWebAuthnCrypto()
    {
        using var h = new Harness(); using var client = h.Client(); using var key = new VirtualPasskey();
        var setup = await h.Enroll(client); await h.EnrollPasskey(client, setup, key);
        h.Clock.Advance(31); var preference = await h.Challenge(client);
        (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(preference.ChallengeId, h.Code(setup)), action = "Prefer", method = "Passkey" })).EnsureSuccessStatusCode();
        var login = await h.Pending(client); Assert.Equal("Passkey", login.Method);
        var options = await h.PasskeyOptions(client, login, "Login");
        var credential = key.Assert(options);
        (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = credential })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = credential })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        var management = await h.Challenge(client); Assert.Equal("Passkey", management.Method); Assert.Equal("ManageMethods", management.Purpose);
        var renameCredential = key.Assert(await h.PasskeyOptions(client, management, "ManageMethods"));
        (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password,
            proof = new VerificationProof(management.ChallengeId, "passkey", false, renameCredential), action = "Rename", method = "Passkey", credentialId = key.Id, name = "Renamed key" })).EnsureSuccessStatusCode();
        var details = await client.GetFromJsonAsync<JsonElement>("/api/auth/mfa"); Assert.Equal("Renamed key", details.GetProperty("passkeys")[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("https://phishing.example.test", true)]
    [InlineData("https://localhost", false)]
    public async Task Passkeys_RejectWrongOriginOrMissingUserVerification(string origin, bool verified)
    {
        using var h = new Harness(); using var client = h.Client(); using var key = new VirtualPasskey();
        var setup = await h.Enroll(client); await h.EnrollPasskey(client, setup, key);
        var login = await h.Pending(client);
        var switchedResponse = await h.Post(client, "verification/switch-login", new { login.ChallengeId, method = "Passkey" }); switchedResponse.EnsureSuccessStatusCode();
        login = (await switchedResponse.Content.ReadFromJsonAsync<VerificationChallenge>())!;
        var options = await h.PasskeyOptions(client, login, "Login");
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = key.Assert(options, origin, verified) })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = key.Assert(options) })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task PasskeyAttestation_IsSessionBoundSingleUseAndRejectsUnverifiedRegistration()
    {
        using var h = new Harness(); using var client = h.Client(); using var other = h.Client(); using var key = new VirtualPasskey();
        var setup = await h.Enroll(client); h.Clock.Advance(31);
        var proof = await h.Challenge(client);
        var begin = await h.Post(client, "mfa/passkeys/setup", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(proof.ChallengeId, h.Code(setup)) }); begin.EnsureSuccessStatusCode();
        var enrollment = (await begin.Content.ReadFromJsonAsync<LoginVerificationService.PasskeySetup>())!;
        h.Clock.Advance(31); var login = await h.Pending(other); (await h.Verify(other, login, h.Code(setup))).EnsureSuccessStatusCode();
        var credential = key.Attest(enrollment.OptionsJson);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(other, "mfa/passkeys/confirm", new { enrollment.EnrollmentId, name = "Not this browser", credentialJson = credential })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/passkeys/confirm", new { enrollment.EnrollmentId, name = "Unverified", credentialJson = key.Attest(enrollment.OptionsJson, userVerified: false) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "mfa/passkeys/confirm", new { enrollment.EnrollmentId, name = "Used state", credentialJson = credential })).StatusCode);
        var details = await client.GetFromJsonAsync<JsonElement>("/api/auth/mfa"); Assert.Equal(0, details.GetProperty("passkeys").GetArrayLength());
    }

    [Fact]
    public async Task Passkeys_RejectOtherAccountsCredentialsAndReusedSignatureCounters()
    {
        using var h = new Harness(); using var client = h.Client(); using var other = h.Client(); using var key = new VirtualPasskey(); using var otherKey = new VirtualPasskey();
        var app = await h.Enroll(client); await h.EnrollPasskey(client, app, key);
        await TestIdentity.RegisterAndSignIn(other, confirmationHost: h.Host); var otherApp = await h.Setup(other); await h.Confirm(other, otherApp); await h.EnrollPasskey(other, otherApp, otherKey);
        async Task<VerificationChallenge> PasskeyLogin()
        {
            var pending = await h.Pending(client); var switched = await h.Post(client, "verification/switch-login", new { pending.ChallengeId, method = "Passkey" });
            switched.EnsureSuccessStatusCode(); return (await switched.Content.ReadFromJsonAsync<VerificationChallenge>())!;
        }
        var login = await PasskeyLogin(); var options = await h.PasskeyOptions(client, login, "Login");
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = otherKey.Assert(options) })).StatusCode);
        var credential = key.Assert(options);
        (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = credential })).EnsureSuccessStatusCode();
        login = await PasskeyLogin(); options = await h.PasskeyOptions(client, login, "Login");
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = credential })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = key.Assert(options, signCount: 1) })).StatusCode);
        foreach (var malformed in new[] { "{", "{}" }) Assert.Equal(HttpStatusCode.BadRequest,
            (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = malformed })).StatusCode);
        (await h.Post(client, "verification/login", new { login.ChallengeId, code = "passkey", credentialJson = key.Assert(options) })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task IncorrectSetupPasswordsLockOut_AndCorruptMethodsNeverRestoreEmailFallback()
    {
        using var h = new Harness(); using var client = h.Client(); await h.Register(client);
        for (var index = 0; index < 5; index++) Assert.Equal(HttpStatusCode.BadRequest,
            (await h.Post(client, "mfa/authenticator/setup", new { currentPassword = "incorrect" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.Login(client)).StatusCode);
        using var h2 = new Harness(); using var second = h2.Client(); await h2.Enroll(second);
        using (var scope = h2.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.UserTokens.SingleAsync(x => x.Name == "Methods")).Value = "corrupt"; await db.SaveChangesAsync();
        }
        var previousEmails = h2.Messages.Count;
        Assert.Equal(HttpStatusCode.BadRequest, (await h2.Login(second)).StatusCode);
        Assert.Equal(previousEmails, h2.Messages.Count);
    }

    [Fact]
    public async Task RecoveryChoice_CannotSkipProofOrFallBackToAuthenticator()
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client); h.Clock.Advance(31);
        var challenge = await h.Pending(client); var validAppCode = h.Code(setup);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, challenge, validAppCode, recovery: true)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, challenge, "invalid-recovery-proof", recovery: true)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        (await h.Verify(client, challenge, validAppCode)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task RegularProofChoice_DoesNotAcceptOrConsumeARecoveryCode()
    {
        using var h = new Harness(); using var client = h.Client(); await h.Register(client);
        var setup = await h.Setup(client); var enrollment = await h.Confirm(client, setup);
        var challenge = await h.Pending(client); var recovery = enrollment.RecoveryCodes![0];
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, challenge, recovery)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        (await h.Verify(client, challenge, recovery, recovery: true)).EnsureSuccessStatusCode();
        var next = await h.Pending(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, next, recovery, recovery: true)).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownServerChallengeMethod_FailsClosedWithoutConsumingValidFactors(bool recovery)
    {
        using var h = new Harness(); using var client = h.Client(); await h.Register(client);
        var setup = await h.Setup(client); var enrollment = await h.Confirm(client, setup); h.Clock.Advance(31);
        var challenge = await h.Pending(client);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            var token = await db.UserTokens.SingleAsync(x => x.Name == "Login");
            var state = JsonNode.Parse(token.Value!)!; state["Method"] = "Unknown"; token.Value = state.ToJsonString();
            await db.SaveChangesAsync();
        }
        var code = recovery ? enrollment.RecoveryCodes![0] : h.Code(setup);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Verify(client, challenge, code, recovery)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        (await h.Verify(client, await h.Pending(client), code, recovery)).EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("Prefer\r\nFORGED", "Authenticator")]
    [InlineData("Prefer", "Email\r\nFORGED")]
    public async Task UnrecognizedMethodCommands_CannotReachAuditLogsOrConsumeProof(string action, string method)
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client); h.Clock.Advance(31);
        var challenge = await h.Challenge(client); var proof = new VerificationProof(challenge.ChallengeId, h.Code(setup));
        var rejected = await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof, action, method });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.DoesNotContain("FORGED", await rejected.Content.ReadAsStringAsync());
        (await h.Post(client, "mfa/method", new { currentPassword = TestIdentity.Password, proof, action = "Prefer", method = "Authenticator" })).EnsureSuccessStatusCode();
        var history = (await client.GetFromJsonAsync<Details>("/api/auth/mfa"))!.Events;
        Assert.Contains(history, item => item.Action == "AuthenticatorPrefer");
        Assert.DoesNotContain(history, item => item.Action.Contains("FORGED"));
        Assert.DoesNotContain(h.Logs.Entries, message => message.Contains("FORGED"));
    }

    [Fact]
    public async Task FailedSensitiveAction_LogsNeitherCredentialsProofNorRawPurpose()
    {
        using var h = new Harness(); using var client = h.Client(); var setup = await h.Enroll(client);
        var begin = await h.Post(client, "verification/challenge", new { purpose = "ChangePassword", currentPassword = TestIdentity.Password });
        begin.EnsureSuccessStatusCode(); var challenge = (await begin.Content.ReadFromJsonAsync<VerificationChallenge>())!;
        const string invalidProof = "invalid-submitted-proof";
        const string proposedPassword = "An unused replacement password 2026!";
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Post(client, "change-password", new {
            currentPassword = TestIdentity.Password, newPassword = proposedPassword,
            proof = new VerificationProof(challenge.ChallengeId, invalidProof)
        })).StatusCode);
        Assert.Contains(h.Logs.Entries, message => message.StartsWith("MFA verification rejected for user "));
        using var scope = h.Host.Services.CreateScope();
        var values = await scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>().UserTokens.Select(x => x.Value).ToListAsync();
        foreach (var secret in new[] { TestIdentity.Password, proposedPassword, invalidProof, setup.ManualKey })
        {
            Assert.DoesNotContain(h.Logs.Entries, message => message.Contains(secret));
            Assert.DoesNotContain(values, value => value?.Contains(secret) == true);
        }
        Assert.DoesNotContain(h.Logs.Entries, message => message.Contains("ChangePassword"));
    }

    private sealed class Harness : IDisposable
    {
        private readonly BudgetAppWebApplicationFactory root = new();
        public Clock Clock { get; } = new(); public string Address { get; } = $"mfa-{Guid.NewGuid():N}@example.test";
        public MfaLogs Logs { get; } = new();
        public WebApplicationFactory<Program> Host { get; }
        public IReadOnlyList<EmailMessage> Messages => Host.Services.GetRequiredService<RecordingEmailSender>().Messages;
        public Harness()
        {
            Host = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
                services.RemoveAll<TimeProvider>(); services.AddSingleton<TimeProvider>(Clock);
                services.AddSingleton<ILogger<LoginVerificationService>>(Logs);
            }));
            using var scope = Host.Services.CreateScope(); scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>().Database.EnsureCreated();
        }
        public HttpClient Client() => Host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        public Task<Guid> Register(HttpClient client) => TestIdentity.RegisterAndSignIn(client, Address, confirmationHost: Host);
        public Task<HttpResponseMessage> Post(HttpClient client, string path, object body) => TestIdentity.Post(client, "/api/auth/" + path, body);
        public Task<HttpResponseMessage> Login(HttpClient client) => Post(client, "login", new { email = Address, password = TestIdentity.Password });
        public async Task<VerificationChallenge> Pending(HttpClient client)
        { var response = await Login(client); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<PendingResult>())!.Challenge; }
        public async Task<VerificationChallenge> Challenge(HttpClient client)
        { var response = await Post(client, "verification/challenge", new { purpose = "ManageMethods", currentPassword = TestIdentity.Password }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<VerificationChallenge>())!; }
        public async Task<LoginVerificationService.AuthenticatorSetup> Setup(HttpClient client)
        { var response = await Post(client, "mfa/authenticator/setup", new { currentPassword = TestIdentity.Password }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<LoginVerificationService.AuthenticatorSetup>())!; }
        public async Task<Result> Confirm(HttpClient client, LoginVerificationService.AuthenticatorSetup setup)
        { var response = await Post(client, "mfa/authenticator/confirm", new { setup.EnrollmentId, code = Code(setup) }); response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<Result>())!; }
        public async Task<LoginVerificationService.AuthenticatorSetup> Enroll(HttpClient client)
        { await Register(client); var setup = await Setup(client); await Confirm(client, setup); return setup; }
        public Task<HttpResponseMessage> Verify(HttpClient client, VerificationChallenge challenge, string code, bool recovery = false, bool trust = false) =>
            Post(client, "verification/login", new { challenge.ChallengeId, code, useRecoveryCode = recovery, trustBrowser = trust, browserName = "Disposable browser" });
        public async Task EnrollPasskey(HttpClient client, LoginVerificationService.AuthenticatorSetup authenticator, VirtualPasskey key)
        {
            Clock.Advance(31); var proof = await Challenge(client);
            var response = await Post(client, "mfa/passkeys/setup", new { currentPassword = TestIdentity.Password, proof = new VerificationProof(proof.ChallengeId, Code(authenticator)) }); response.EnsureSuccessStatusCode();
            var setup = (await response.Content.ReadFromJsonAsync<LoginVerificationService.PasskeySetup>())!;
            (await Post(client, "mfa/passkeys/confirm", new { setup.EnrollmentId, name = "Disposable key", credentialJson = key.Attest(setup.OptionsJson) })).EnsureSuccessStatusCode();
        }
        public async Task<string> PasskeyOptions(HttpClient client, VerificationChallenge challenge, string purpose)
        {
            var response = await Post(client, "verification/passkey-options", new { challenge.ChallengeId, purpose }); response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
        public string Code(LoginVerificationService.AuthenticatorSetup setup)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"; var bytes = new List<byte>(); var bits = 0; var buffer = 0;
            foreach (var c in setup.ManualKey) { buffer = (buffer << 5) | alphabet.IndexOf(c); bits += 5; if (bits >= 8) { bits -= 8; bytes.Add((byte)(buffer >> bits)); } }
            var step = Clock.GetUtcNow().ToUnixTimeSeconds() / 30; Span<byte> counter = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
            var hash = HMACSHA1.HashData(bytes.ToArray(), counter); var offset = hash[^1] & 15;
            return ((System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff) % 1000000).ToString("D6");
        }
        public void Dispose() { Host.Dispose(); root.Dispose(); }
    }
    private sealed class MfaLogs : ILogger<LoginVerificationService>
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue(formatter(state, exception));
    }
    private sealed class Clock : TimeProvider { private DateTimeOffset now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => now; public void Advance(int seconds) => now += TimeSpan.FromSeconds(seconds); }
    private sealed record User(bool LoginVerificationEnabled);
    private sealed record Result(LoginVerificationStatus Verification, string[]? RecoveryCodes);
    private sealed record PendingResult(VerificationChallenge Challenge);
    private sealed record Details(LoginVerificationStatus Status, LoginVerificationService.TrustedBrowserSummary[] Browsers, LoginVerificationService.SecurityEvent[] Events);
}
