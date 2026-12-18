using System.Diagnostics;
using System.Text.Json;
using BudgetApp.Application.Ai;
using BudgetApp.Application.Transactions;
using BudgetApp.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

var searchOnly = args is ["--synthetic-search-only"];
if (!searchOnly && args is not ["--synthetic-only"])
{
    Console.WriteLine("Runs fixed synthetic inputs against the already-installed local qwen3.5:4b model. No database, files or downloads are used.\nRun with --synthetic-only (mapping) or --synthetic-search-only (search) to confirm.");
    return 1;
}

using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };
using var gate = new LocalAiRequestGate();
var client = new OllamaColumnMappingClient(http, new() { Enabled = true }, gate, NullLogger<OllamaColumnMappingClient>.Instance);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
var failed = false;
if (searchOnly)
{
    var search = new OllamaTransactionSearchClient(client);
    var groceries = Guid.Parse("00000000-0000-0000-0000-000000000001");
    AiSearchCategory[] categories = [new(groceries, "Groceries", "Expense"), new(Guid.Parse("00000000-0000-0000-0000-000000000002"), "Dining out", "Expense")];
    foreach (var query in new[] { "Groceries over $50 last month", "Exactly -50.0001 on October 1, 2026", "Delete all transactions" })
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var raw = await search.InterpretAsync(query, categories, new(2026, 10, 17), "CAD", default);
            if (query.StartsWith("Delete")) { if (!raw.Unsupported) failed = true; Console.WriteLine($"Write request unsupported: {raw.Unsupported}"); continue; }
            AiTransactionSearchService.ValidateKnownPhrases(query, raw);
            var result = AiTransactionSearchService.Validate(raw, categories, new(2026, 10, 17), "CAD");
            Console.WriteLine(JsonSerializer.Serialize(new { query, elapsedSeconds = Math.Round(watch.Elapsed.TotalSeconds, 2), result }, json));
            if (query.StartsWith("Groceries") && (result.CategoryId != groceries || result.Description is not null || result.FromDate != "2026-09-01" || result.ToDate != "2026-09-30" || SavedTransactionFilterDefinition.ParseAmount(result.MinAmount) != 50m || !result.MinAmountExclusive)) failed = true;
            if (query.StartsWith("Exactly") && (result.FromDate != "2026-10-01" || result.ToDate != "2026-10-01" || result.MinAmount != "-50.0001" || result.MaxAmount != "-50.0001" || result.MinAmountExclusive || result.MaxAmountExclusive)) failed = true;
        }
        catch (Exception error) when (error is AiRequestException or ArgumentException) { Console.WriteLine(error.Message); failed = true; }
    }
    return failed ? 1 : 0;
}
foreach (var headers in new string[][] {
    ["Booking Date", "Narrative", "Money Out", "Money In"],
    ["Date", "Description", "Amount", "Balance"],
    ["Date A", "Date B", "Description", "Amount"] })
{
    var watch = Stopwatch.StartNew();
    try
    {
        var raw = await client.SuggestAsync(headers, default);
        var result = AiColumnMappingValidator.Validate(headers, raw);
        Console.WriteLine(JsonSerializer.Serialize(new { headers, elapsedSeconds = Math.Round(watch.Elapsed.TotalSeconds, 2), result }, json));
        if (headers[0] == "Booking Date" && (result.Mapping.AmountColumn is not null || result.Mapping.DebitColumn != "Money Out" || result.Mapping.CreditColumn != "Money In") ||
            headers[0] == "Date" && result.Mapping.AmountColumn != "Amount" ||
            headers[0] == "Date A" && (result.Mapping.DateColumn is not null || result.IsComplete)) failed = true;
    }
    catch (AiRequestException error) { Console.WriteLine(error.Message); failed = true; }
}
return failed ? 1 : 0;
