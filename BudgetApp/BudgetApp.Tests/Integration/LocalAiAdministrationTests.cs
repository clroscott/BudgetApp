using System.Net;
using System.Net.Http.Json;
using BudgetApp.Application.Ai;
using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Ai;
using BudgetApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetApp.Tests.Integration;

public sealed partial class ApplicationAdministrationTests
{
    private static async Task<AdministrativeActionRequest> AiRequest(Harness h, HttpClient admin, bool enabled)
    {
        var settings = (await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!;
        return new(Guid.NewGuid(), h.AdminId, enabled ? ApplicationAdministrationService.EnableAi : ApplicationAdministrationService.DisableAi,
            "Disposable test of installation AI control.", settings.Version, TestIdentity.Password);
    }

    [Theory]
    [InlineData(ApplicationAdministratorRole.SupportAdministrator)]
    [InlineData(ApplicationAdministratorRole.InstallationOwner)]
    public async Task AiSwitch_IsDurableAuditedIdempotentAndDoesNotChangeUsersOrSendNotice(ApplicationAdministratorRole role)
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin, role: role);
        var initial = (await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!;
        Assert.False(initial.Enabled); Assert.False(initial.RequestedEnabled);
        var request = await AiRequest(h, admin, true); var challenge = await h.Prepare(admin, request);
        using (var before = h.Host.Services.CreateScope())
            Assert.Null((await before.ServiceProvider.GetRequiredService<BudgetAppDbContext>().ApplicationAdministrationStates.SingleAsync()).AiEnabled);
        var emails = h.Sender.Messages.Count;
        var result = await h.Complete(admin, request, h.Proof(challenge)); result.EnsureSuccessStatusCode();
        Assert.Contains("turned on", (await result.Content.ReadFromJsonAsync<AdministrativeActionResult>())!.Message);
        var enabled = (await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!;
        Assert.True(enabled.Enabled); Assert.NotEqual(initial.Version, enabled.Version);
        Assert.Equal(emails, h.Sender.Messages.Count); Assert.Equal(1, await h.AuditCount());
        (await h.Complete(admin, request, h.Proof(challenge))).EnsureSuccessStatusCode();
        Assert.Equal(enabled, await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"));
        Assert.Equal(1, await h.AuditCount());
        Assert.Equal(HttpStatusCode.Conflict, (await h.Complete(admin, request with { Reason = "Changed operation details" }, h.Proof(challenge))).StatusCode);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            Assert.True((await db.ApplicationAdministrationStates.SingleAsync()).AiEnabled);
            Assert.True((await scope.ServiceProvider.GetRequiredService<IAiAvailability>().GetAvailabilityAsync(default)).Enabled);
            Assert.True((await db.Users.SingleAsync(x => x.Id == h.AdminId)).TwoFactorEnabled);
            Assert.False(await db.AuditEvents.AnyAsync()); Assert.False(await db.Transactions.AnyAsync());
        }
        h.Clock.Advance(61);
        var off = await AiRequest(h, admin, false); var offChallenge = await h.Prepare(admin, off);
        (await h.Complete(admin, off, h.Proof(offChallenge))).EnsureSuccessStatusCode();
        var response = await admin.GetAsync("/api/admin/ai/settings"); Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.False((await response.Content.ReadFromJsonAsync<LocalAiSettings>())!.Enabled);
        Assert.False((await admin.GetFromJsonAsync<AiModelStatus>("/api/admin/ai/status"))!.Enabled);
        (await h.Complete(admin, request, h.Proof(challenge))).EnsureSuccessStatusCode();
        Assert.False((await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!.Enabled);
        Assert.Equal(2, await h.AuditCount());
    }

    [Fact]
    public async Task AiSwitch_RequiresPasswordFreshProofAndCsrf_AndRejectsStaleVersion()
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin);
        var request = await AiRequest(h, admin, true);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/actions/prepare", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", request with { CurrentPassword = "wrong" })).StatusCode);
        var challenge = await h.Prepare(admin, request);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Complete(admin, request, new(challenge.ChallengeId, "not-a-code"))).StatusCode);
        Assert.False((await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!.Enabled);
        Assert.Equal("VerificationFailed", (await h.Event(request.OperationId)).Outcome);
        h.Clock.Advance(61); request = await AiRequest(h, admin, true); challenge = await h.Prepare(admin, request);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.ApplicationAdministrationStates.SingleAsync()).AiSettingsVersion = Guid.NewGuid().ToString("N"); await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await h.Complete(admin, request, h.Proof(challenge))).StatusCode);
        Assert.Equal("Conflict", (await h.Event(request.OperationId)).Outcome);
        Assert.False((await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!.Enabled);
    }

    [Theory]
    [InlineData(true, false)] [InlineData(false, true)]
    public async Task AiSwitch_RespectsOperatorBlockAndInvalidConfiguration_ButAlwaysPermitsTurningOff(bool blocked, bool invalid)
    {
        using var h = new Harness(forceAiOff: blocked, invalidAiModel: invalid); using var admin = h.Client(); await h.Admin(admin);
        var request = await AiRequest(h, admin, true);
        Assert.Equal(HttpStatusCode.Conflict, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", request)).StatusCode);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.ApplicationAdministrationStates.SingleAsync()).AiEnabled = true; await db.SaveChangesAsync();
        }
        request = await AiRequest(h, admin, false); var challenge = await h.Prepare(admin, request);
        (await h.Complete(admin, request, h.Proof(challenge))).EnsureSuccessStatusCode();
        Assert.False((await admin.GetFromJsonAsync<LocalAiSettings>("/api/admin/ai/settings"))!.RequestedEnabled);
    }

    [Fact]
    public async Task AiSettings_AreNotHouseholdControls_AndOperationsCannotTargetAnotherUser()
    {
        using var h = new Harness(); using var admin = h.Client(); using var anonymous = h.Client(); await h.Admin(admin);
        var (targetId, ordinary) = await h.Target(); using var target = ordinary;
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/ai/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await target.GetAsync("/api/admin/ai/settings")).StatusCode);
        var request = await AiRequest(h, admin, true);
        Assert.Equal(HttpStatusCode.Forbidden, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", request with { TargetUserId = targetId })).StatusCode);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            db.ApplicationAdministratorGrants.Remove(await db.ApplicationAdministratorGrants.SingleAsync()); await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await TestIdentity.Post(admin, "/api/admin/actions/prepare", request)).StatusCode);
    }
}
