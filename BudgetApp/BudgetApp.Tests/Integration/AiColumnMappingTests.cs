using System.Net;
using System.Net.Http.Json;
using System.Text;
using BudgetApp.Application.Ai;
using BudgetApp.Domain.Accounts;
using BudgetApp.Domain.Households;
using BudgetApp.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BudgetApp.Tests.Integration;

public sealed partial class AiColumnMappingTests
{
    private sealed class FakeAi : IAiColumnMappingClient
    {
        public int Calls { get; private set; }
        public Func<Task>? DuringRequest { get; set; }
        public AiFailure? Failure { get; set; }
        public AiColumnMapping Mapping { get; set; } = new("Date", "Description", null, null, "Amount");
        public async Task<AiColumnMapping> SuggestAsync(IReadOnlyList<string> headers, CancellationToken ct)
        { Calls++; if (DuringRequest is not null) await DuringRequest(); if (Failure is { } failure) throw new AiRequestException(failure); return Mapping; }
        public Task<AiModelStatus> GetStatusAsync(CancellationToken ct) => Task.FromResult(new AiModelStatus(true, "OllamaLocal", "qwen3.5:4b", true));
    }
    private sealed class Harness : IDisposable
    {
        private readonly BudgetAppWebApplicationFactory root = new();
        public FakeAi Ai { get; } = new();
        public FakeSearch Search { get; } = new();
        public WebApplicationFactory<Program> Host { get; }
        public Harness(bool fake = true, int permitLimit = 1000)
        {
            Host = root.WithWebHostBuilder(builder => {
                builder.UseSetting("AiRateLimit:PermitLimit", permitLimit.ToString());
                if (fake) builder.UseSetting("Ai:Enabled", "true");
                // An invalid, disabled AI configuration must not break normal app startup.
                if (!fake) { builder.UseSetting("Ai:Enabled", "false"); builder.UseSetting("Ai:Model", "not a model"); builder.UseSetting("Ai:Port", "-1"); }
                if (fake) builder.ConfigureTestServices(services => {
                    services.RemoveAll<IAiColumnMappingClient>(); services.AddSingleton<IAiColumnMappingClient>(Ai);
                    services.RemoveAll<IAiTransactionSearchClient>(); services.AddSingleton<IAiTransactionSearchClient>(Search);
                });
            });
            using var scope = Host.Services.CreateScope(); scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>().Database.EnsureCreated();
        }
        public HttpClient Client() => Host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        public async Task<(Guid UserId, Guid HouseholdId, Guid AccountId)> Setup(HttpClient client, bool confirmed = true)
        {
            var user = await TestIdentity.RegisterAndSignIn(client, confirmationHost: confirmed ? Host : null);
            var householdResponse = await TestIdentity.Post(client, "/api/households", new { name = "Synthetic AI household", defaultCurrency = "CAD", timeZoneId = "UTC" });
            householdResponse.EnsureSuccessStatusCode(); var household = (await householdResponse.Content.ReadFromJsonAsync<IdResponse>())!.Id;
            var accountResponse = await TestIdentity.Post(client, $"/api/households/{household}/accounts", new { name = "Synthetic checking", type = "Chequing", scope = "Household", currency = "CAD" });
            accountResponse.EnsureSuccessStatusCode(); return (user, household, (await accountResponse.Content.ReadFromJsonAsync<IdResponse>())!.Id);
        }
        public Task<HttpResponseMessage> Suggest(HttpClient client, Guid household, Guid account, string[]? headers = null) =>
            TestIdentity.Post(client, $"/api/households/{household}/ai/column-mapping", new { accountId = account, headers = headers ?? ["Date", "Description", "Amount"] });
        public void Dispose() { Host.Dispose(); root.Dispose(); }
    }
    private sealed record IdResponse(Guid Id);

    [Fact]
    public async Task RateLimit_IsPerUser_AndDoesNotBlockRegularImports()
    {
        using var h = new Harness(permitLimit: 1); using var one = h.Client(); using var two = h.Client();
        var (_, household, account) = await h.Setup(one); var (_, otherHousehold, otherAccount) = await h.Setup(two);
        (await h.Suggest(one, household, account)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.TooManyRequests, (await h.Suggest(one, household, account)).StatusCode);
        (await h.Suggest(two, otherHousehold, otherAccount)).EnsureSuccessStatusCode();
        await RegularImport(one, household, account); Assert.Equal(2, h.Ai.Calls);
    }

    [Fact]
    public async Task UnconfirmedEmailCannotUseAi()
    {
        using var h = new Harness(); using var client = h.Client(); var (user, household, account) = await h.Setup(client);
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.Users.SingleAsync(x => x.Id == user)).EmailConfirmed = false; await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Suggest(client, household, account)).StatusCode); Assert.Equal(0, h.Ai.Calls);
    }

    [Fact]
    public async Task SuggestionIsReadOnlyNoStoreAndNeverApproved_AndRejectsUnsafeProviderMapping()
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, account) = await h.Setup(client);
        using var scope = h.Host.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
        var auditBefore = await db.AuditEvents.CountAsync();
        var response = await h.Suggest(client, household, account); response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        var suggestion = (await response.Content.ReadFromJsonAsync<AiMappingSuggestion>())!;
        Assert.True(suggestion.RequiresConfirmation); Assert.True(suggestion.IsComplete); Assert.Equal("Amount", suggestion.Mapping.AmountColumn);
        Assert.False(await db.Transactions.AnyAsync()); Assert.False(await db.ImportFiles.AnyAsync()); Assert.False(await db.ImportProfiles.AnyAsync());
        Assert.Equal(auditBefore, await db.AuditEvents.CountAsync());
        h.Ai.Mapping = new("Date", "Description", "Amount", null, "Amount");
        Assert.Equal(HttpStatusCode.BadGateway, (await h.Suggest(client, household, account)).StatusCode);
    }
    [Fact]
    public async Task PermissionAndCsrfFailuresNeverCallAi_ViewerMayUseOnlyOwnPersonalAccount()
    {
        using var h = new Harness(); using var owner = h.Client(); using var viewer = h.Client(); using var outsider = h.Client(); using var anonymous = h.Client();
        var (ownerId, household, shared) = await h.Setup(owner);
        var viewerId = await TestIdentity.RegisterAndSignIn(viewer, confirmationHost: h.Host);
        await TestIdentity.RegisterAndSignIn(outsider, confirmationHost: h.Host);
        Guid ownId; Guid privateId;
        using (var scope = h.Host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>(); var now = DateTimeOffset.UtcNow;
            var home = await db.Households.SingleAsync(x => x.Id == household);
            db.HouseholdMembers.Add(home.AddInvitedMember(viewerId, HouseholdRole.Viewer, ownerId, now));
            var own = Account.CreatePersonal(household, viewerId, "Viewer private", AccountType.Chequing, "CAD", null, null, now);
            var other = Account.CreatePersonal(household, ownerId, "Owner private", AccountType.Chequing, "CAD", null, null, now);
            db.Accounts.AddRange(own, other); await db.SaveChangesAsync(); ownId = own.Id; privateId = other.Id;
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.Suggest(anonymous, household, shared)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Suggest(outsider, household, shared)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await h.Suggest(viewer, household, shared)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await h.Suggest(viewer, household, privateId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await h.Suggest(owner, household, ownId)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/households/{household}/ai/column-mapping", new { accountId = shared, headers = new[] { "Date" } })).StatusCode);
        Assert.Equal(0, h.Ai.Calls);
        (await h.Suggest(viewer, household, ownId)).EnsureSuccessStatusCode(); Assert.Equal(1, h.Ai.Calls);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/admin/ai/status")).StatusCode);
    }
    [Fact]
    public async Task InputLimitsArchivedAccountsAndPermissionLossAreEnforced()
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, account) = await h.Setup(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Suggest(client, household, account, ["Date", "date"])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Suggest(client, household, account, Enumerable.Range(0, 33).Select(i => $"C{i}").ToArray())).StatusCode);
        Assert.Equal(0, h.Ai.Calls);
        h.Ai.DuringRequest = async () => {
            using var scope = h.Host.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            (await db.Accounts.SingleAsync(x => x.Id == account)).Archive(DateTimeOffset.UtcNow); await db.SaveChangesAsync();
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Suggest(client, household, account)).StatusCode);
        Assert.Equal(1, h.Ai.Calls);
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Suggest(client, household, account)).StatusCode); Assert.Equal(1, h.Ai.Calls);
    }
    [Theory]
    [InlineData(AiFailure.Busy, 429)] [InlineData(AiFailure.Timeout, 504)] [InlineData(AiFailure.Unavailable, 503)]
    public async Task FailuresStayControlled_AndRegularImportBypassesAi(AiFailure failure, int status)
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, account) = await h.Setup(client);
        h.Ai.Failure = failure;
        Assert.Equal(status, (int)(await h.Suggest(client, household, account)).StatusCode);
        await RegularImport(client, household, account);
        Assert.Equal(1, h.Ai.Calls);
    }
    [Fact]
    public async Task DisabledAiWithBrokenSettings_DoesNotBreakNormalInspectionOrStaging()
    {
        using var h = new Harness(fake: false); using var client = h.Client(); var (_, household, account) = await h.Setup(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await h.Suggest(client, household, account)).StatusCode);
        await RegularImport(client, household, account);
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task AdministrativeSwitch_DiscardsInflightResultsEvenIfReenabled(bool reenabled)
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, account) = await h.Setup(client);
        h.Ai.DuringRequest = async () => {
            using var scope = h.Host.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            var state = await db.ApplicationAdministrationStates.SingleAsync(); state.AiEnabled = reenabled;
            state.AiSettingsVersion = Guid.NewGuid().ToString("N"); await db.SaveChangesAsync();
        };
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await h.Suggest(client, household, account)).StatusCode);
        Assert.Equal(1, h.Ai.Calls); await RegularImport(client, household, account);
        if (!reenabled) { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await h.Suggest(client, household, account)).StatusCode); Assert.Equal(1, h.Ai.Calls); }
    }
    private static async Task RegularImport(HttpClient client, Guid household, Guid account)
    {
        foreach (var suffix in new[] { "import-profiles/inspect", "imports" })
        {
            var token = (await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/auth/antiforgery")).GetProperty("token").GetString();
            using var body = new MultipartFormDataContent(); body.Add(new StringContent(account.ToString()), "accountId");
            body.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("Date,Description,Amount\n2026-10-17,Synthetic only,12.34\n")), "file", "synthetic.csv");
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/households/{household}/{suffix}") { Content = body };
            request.Headers.Add("X-XSRF-TOKEN", token);
            (await client.SendAsync(request)).EnsureSuccessStatusCode();
        }
    }
}

public sealed partial class ApplicationAdministrationTests
{
    [Fact]
    public async Task AiStatus_IsOperatorOnly_AndDisabledDoesNotConnect()
    {
        using var h = new Harness(); using var admin = h.Client(); await h.Admin(admin);
        var response = await admin.GetAsync("/api/admin/ai/status"); response.EnsureSuccessStatusCode();
        Assert.False((await response.Content.ReadFromJsonAsync<AiModelStatus>())!.Enabled); Assert.True(response.Headers.CacheControl!.NoStore);
    }
}
