using System.Net;
using System.Net.Http.Json;
using BudgetApp.Application.Ai;
using BudgetApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetApp.Tests.Integration;

public sealed partial class AiColumnMappingTests
{
    private sealed class FakeSearch : IAiTransactionSearchClient
    {
        public int Calls { get; private set; }
        public AiSearchPlan Plan { get; set; } = new("LastMonth", null, null, null, null, null, false, null, "50", null, true, false, false, false);
        public Func<Task>? DuringRequest { get; set; }
        public IReadOnlyList<AiSearchCategory> Categories { get; private set; } = [];
        public async Task<AiSearchPlan> InterpretAsync(string query, IReadOnlyList<AiSearchCategory> categories, DateOnly today, string? currency, CancellationToken ct)
        { Calls++; Categories = categories; if (DuringRequest is not null) await DuringRequest(); return Plan; }
    }
    private static Task<HttpResponseMessage> SearchRequest(Harness h, HttpClient client, Guid household, string query = "Over 50 last month", string? currency = "CAD") =>
        TestIdentity.Post(client, $"/api/households/{household}/ai/transaction-search", new { query, currency });

    [Fact]
    public async Task SearchSuggestion_IsReadOnlyPermissionCheckedAndNoStore()
    {
        using var h = new Harness(); using var client = h.Client(); using var outsider = h.Client(); using var anonymous = h.Client();
        var (_, household, _) = await h.Setup(client); await TestIdentity.RegisterAndSignIn(outsider, confirmationHost: h.Host);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SearchRequest(h, anonymous, household)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SearchRequest(h, outsider, household)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/households/{household}/ai/transaction-search", new { query = "groceries" })).StatusCode);
        Assert.Equal(0, h.Search.Calls);
        var response = await SearchRequest(h, client, household); response.EnsureSuccessStatusCode(); Assert.True(response.Headers.CacheControl!.NoStore);
        var suggestion = (await response.Content.ReadFromJsonAsync<AiSearchSuggestion>())!;
        Assert.True(suggestion.RequiresConfirmation); Assert.Equal("50", suggestion.MinAmount); Assert.True(suggestion.MinAmountExclusive);
        using var scope = h.Host.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
        var ids = await db.Categories.Where(x => x.HouseholdId == household).Select(x => x.Id).ToListAsync();
        Assert.All(h.Search.Categories, item => Assert.Contains(item.Id, ids));
        Assert.False(await db.Transactions.AnyAsync()); Assert.False(await db.ImportFiles.AnyAsync()); Assert.False(await db.AdministrativeAuditEvents.AnyAsync());
    }
    [Fact]
    public async Task SearchLimitsAndUnrepresentableOrAmbiguousRequestsFailClearly()
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, _) = await h.Setup(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await SearchRequest(h, client, household, new string('a', 501))).StatusCode);
        Assert.Equal(0, h.Search.Calls);
        Assert.Equal(HttpStatusCode.BadRequest, (await SearchRequest(h, client, household, currency: null)).StatusCode);
        h.Search.Plan = h.Search.Plan with { Unsupported = true };
        Assert.Equal(HttpStatusCode.BadRequest, (await SearchRequest(h, client, household)).StatusCode);
        h.Search.Plan = h.Search.Plan with { Unsupported = false, ClarificationNeeded = true };
        Assert.Equal(HttpStatusCode.BadRequest, (await SearchRequest(h, client, household)).StatusCode);
    }
    [Theory]
    [InlineData("over 1,50")]
    [InlineData("over 1k")]
    [InlineData("over 50 or under 10")]
    [InlineData("description contains \"unfinished")]
    public async Task SearchRejectsBadKnownPhrasesBeforeCallingTheModel(string query)
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, _) = await h.Setup(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await SearchRequest(h, client, household, query)).StatusCode);
        Assert.Equal(0, h.Search.Calls);
    }

    [Fact]
    public async Task SearchChecksTheFullThousandsAmountAndDoesNotAcceptOne()
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, _) = await h.Setup(client);
        h.Search.Plan = h.Search.Plan with { MinAmount = "1000" };
        (await SearchRequest(h, client, household, "over $1,000 last month")).EnsureSuccessStatusCode();
        h.Search.Plan = h.Search.Plan with { MinAmount = "1" };
        Assert.Equal(HttpStatusCode.BadGateway, (await SearchRequest(h, client, household, "over $1,000 last month")).StatusCode);
    }
    [Fact]
    public async Task SearchCannotReturnLateResultsAfterGlobalDisable_AndOrdinarySearchStillWorks()
    {
        using var h = new Harness(); using var client = h.Client(); var (_, household, _) = await h.Setup(client);
        h.Search.DuringRequest = async () => {
            using var scope = h.Host.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>();
            var state = await db.ApplicationAdministrationStates.SingleAsync(); state.AiEnabled = false; state.AiSettingsVersion = Guid.NewGuid().ToString("N"); await db.SaveChangesAsync();
        };
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SearchRequest(h, client, household)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SearchRequest(h, client, household)).StatusCode); Assert.Equal(1, h.Search.Calls);
        (await client.GetAsync($"/api/households/{household}/transactions")).EnsureSuccessStatusCode();
    }
}
