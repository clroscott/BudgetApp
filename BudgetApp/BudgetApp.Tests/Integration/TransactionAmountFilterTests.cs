using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BudgetApp.Application.Transactions;
using BudgetApp.Domain.Accounts;
using BudgetApp.Domain.Transactions;
using BudgetApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetApp.Tests.Integration;

public sealed class TransactionAmountFilterTests
{
    [Fact]
    public async Task ExactSignedLimitsReconcilePagesTotalsExportAndSavedFilters_WithoutCrossCurrencyConversionOrPrivateLeakage()
    {
        using var factory = new BudgetAppWebApplicationFactory(); using var client = factory.CreateAuthenticatedTestClient(); using var other = factory.CreateAuthenticatedTestClient();
        var user = await TestIdentity.RegisterAndSignIn(client, confirmationHost: factory);
        var otherUser = await TestIdentity.RegisterAndSignIn(other, confirmationHost: factory);
        var created = await TestIdentity.Post(client, "/api/households", new { name = "Synthetic amount limits", defaultCurrency = "CAD", timeZoneId = "UTC" }); created.EnsureSuccessStatusCode();
        var household = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BudgetAppDbContext>(); var now = DateTimeOffset.UtcNow;
            var cad = Account.CreateHousehold(household, "Synthetic CAD", AccountType.Chequing, "CAD", null, null, now);
            var usd = Account.CreateHousehold(household, "Synthetic USD", AccountType.Chequing, "USD", null, null, now);
            var hidden = Account.CreatePersonal(household, otherUser, "PRIVATE ACCOUNT", AccountType.Chequing, "CAD", null, null, now);
            db.Accounts.AddRange(cad, usd, hidden);
            foreach (var amount in new[] { 50m, 50.0001m, 50.0002m, -50m }.Concat(Enumerable.Repeat(100m, 101)))
                db.Transactions.Add(Transaction.CreateManual(household, cad.Id, null, new(2026, 10, 1), null, amount, $"Synthetic amount {amount}", null, null, false, user, now));
            db.Transactions.Add(Transaction.CreateManual(household, usd.Id, null, new(2026, 10, 1), null, 200m, "USD record", null, null, false, user, now));
            db.Transactions.Add(Transaction.CreateManual(household, hidden.Id, null, new(2026, 10, 1), null, 999m, "PRIVATE DESCRIPTION", null, null, false, otherUser, now));
            await db.SaveChangesAsync();
        }
        var path = $"/api/households/{household}/transactions";
        var first = (await client.GetFromJsonAsync<JsonElement>(path + "?currency=CAD&minAmount=50&minAmountExclusive=true"));
        Assert.Equal(103, first.GetProperty("totalCount").GetInt32()); Assert.Equal(100, first.GetProperty("items").GetArrayLength());
        Assert.Equal(10200.0003m, first.GetProperty("totalsByCurrency").GetProperty("CAD").GetDecimal());
        var second = await client.GetFromJsonAsync<JsonElement>(path + "?currency=CAD&minAmount=50&minAmountExclusive=true&page=2");
        Assert.Equal(3, second.GetProperty("items").GetArrayLength()); Assert.Equal(first.GetProperty("totalsByCurrency").ToString(), second.GetProperty("totalsByCurrency").ToString());
        var exact = await client.GetFromJsonAsync<JsonElement>(path + "?currency=CAD&minAmount=50.0001&maxAmount=50.0001");
        Assert.Equal(1, exact.GetProperty("totalCount").GetInt32());
        var negative = await client.GetFromJsonAsync<JsonElement>(path + "?maxAmount=0&maxAmountExclusive=true");
        Assert.Equal(1, negative.GetProperty("totalCount").GetInt32());
        var mixed = await client.GetStringAsync(path + "?minAmount=50&minAmountExclusive=true"); Assert.DoesNotContain("PRIVATE", mixed);
        Assert.Equal(200m, JsonDocument.Parse(mixed).RootElement.GetProperty("totalsByCurrency").GetProperty("USD").GetDecimal());
        var export = await client.GetStringAsync(path + "/export.csv?currency=CAD&minAmount=50.0001&maxAmount=50.0001");
        Assert.Contains("50.0001", export); Assert.DoesNotContain("50.0002", export); Assert.DoesNotContain("PRIVATE", export);
        foreach (var query in new[] { "minAmount=50&maxAmount=50&minAmountExclusive=true", "minAmount=50.00001", "maxAmountExclusive=true" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?" + query)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "/export.csv?" + query)).StatusCode);
        }
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/auth/antiforgery")).GetProperty("token").GetString();
        var filterId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/households/{household}/transaction-filters/{filterId}") {
            Content = JsonContent.Create(new { name = "Strict amount", filters = new SavedTransactionFilterDefinition("", "all", "", "", "", "", "", "", "", "", "", "", "CAD", false, "50.0001", "100", true, false) })
        }; request.Headers.Add("X-XSRF-TOKEN", token);
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
        var saved = await client.GetFromJsonAsync<JsonElement>($"/api/households/{household}/transaction-filters/{filterId}");
        Assert.Equal("50.0001", saved.GetProperty("filters").GetProperty("minAmount").GetString()); Assert.True(saved.GetProperty("filters").GetProperty("minAmountExclusive").GetBoolean());
    }
}
