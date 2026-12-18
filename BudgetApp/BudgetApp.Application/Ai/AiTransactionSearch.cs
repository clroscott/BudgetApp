using System.Globalization;
using System.Text.Json;
using BudgetApp.Application.Categories;
using BudgetApp.Application.Households;
using BudgetApp.Application.Transactions;

namespace BudgetApp.Application.Ai;

public sealed record AiSearchCategory(Guid Id, string Name, string Type);
public sealed record AiSearchPlan(string DateMode, int? PastDays, string? FromDate, string? ToDate, Guid? CategoryId,
    string? CategoryType, bool UncategorizedOnly, string? Description, string? MinAmount, string? MaxAmount,
    bool MinAmountExclusive, bool MaxAmountExclusive, bool Unsupported, bool ClarificationNeeded);
public sealed record AiSearchSuggestion(string? FromDate, string? ToDate, Guid? CategoryId, string? CategoryType,
    bool UncategorizedOnly, string? Description, string? MinAmount, string? MaxAmount, bool MinAmountExclusive, bool MaxAmountExclusive)
{
    public bool RequiresConfirmation => true;
}
public interface IAiTransactionSearchClient
{
    Task<AiSearchPlan> InterpretAsync(string query, IReadOnlyList<AiSearchCategory> categories, DateOnly today, string? currency, CancellationToken ct);
}

public sealed class AiTransactionSearchService(IAiTransactionSearchClient client, IAiAvailability availability,
    HouseholdAuthorizationService authorization, IHouseholdRepository households, ICategoryRepository categories, TimeProvider clock)
{
    public async Task<AiSearchSuggestion> SuggestAsync(Guid householdId, Guid userId, string query, string? currency, CancellationToken ct)
    {
        await authorization.RequireViewAsync(householdId, userId, ct);
        if (string.IsNullOrWhiteSpace(query) || query.Length > 500 || query.Any(char.IsControl))
            throw new ArgumentException("Describe your search in one line (maximum 500 characters).");
        var phraseChecks = AiSearchPhraseChecks.Create(query);
        var before = await availability.GetAvailabilityAsync(ct);
        if (!before.Enabled) throw new AiRequestException(AiFailure.Disabled);
        var household = (await households.GetActiveMembershipsAsync(userId, ct)).Single(x => x.HouseholdId == householdId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(household.TimeZoneId)).DateTime);
        var catalog = await Catalog(householdId, ct);
        currency = TransactionSearchCriteria.Create(null, null, null, null, null, false, null, currency: currency).Currency;
        var plan = await client.InterpretAsync(query.Trim(), catalog, today, currency, ct);
        await authorization.RequireViewAsync(householdId, userId, ct);
        var after = await availability.GetAvailabilityAsync(ct);
        if (!after.Enabled || before.Version != after.Version) throw new AiRequestException(AiFailure.Disabled);
        var currentCatalog = await Catalog(householdId, ct);
        if (!catalog.SequenceEqual(currentCatalog)) throw new ArgumentException("Category choices changed. Preview your search again.");
        phraseChecks.Validate(plan);
        return Validate(plan, catalog, today, currency);
    }
    private async Task<AiSearchCategory[]> Catalog(Guid householdId, CancellationToken ct)
    {
        var records = (await categories.ListAsync(householdId, ct)).OrderBy(x => x.Id).ToArray();
        var catalog = records.Select(x => new AiSearchCategory(x.Id,
            x.ParentCategoryId is { } parent ? $"{records.FirstOrDefault(p => p.Id == parent)?.Name} / {x.Name}" : x.Name, x.Type.ToString())).ToArray();
        if (catalog.Length > 64 || JsonSerializer.SerializeToUtf8Bytes(catalog).Length > 8000)
            throw new ArgumentException("There are too many category choices for local AI search. Use the regular filters.");
        return catalog;
    }
    public static AiSearchSuggestion Validate(AiSearchPlan plan, IReadOnlyList<AiSearchCategory> catalog, DateOnly today, string? currency)
    {
        if (plan.Unsupported) throw new ArgumentException("That request cannot be represented by these filters. Try dates, category, description or signed amount limits; keep account, currency and budget choices in the regular controls.");
        if (plan.ClarificationNeeded) throw new ArgumentException("Please make the category, date or signed amount more specific, then preview again.");
        try
        {
            var category = catalog.SingleOrDefault(x => x.Id == plan.CategoryId);
            if (plan.CategoryId.HasValue && category is null || plan.UncategorizedOnly && (plan.CategoryId.HasValue || plan.CategoryType is not null)) throw new AiRequestException(AiFailure.InvalidResponse);
            if (category is not null && plan.CategoryType is not null && category.Type != plan.CategoryType) throw new AiRequestException(AiFailure.InvalidResponse);
            var first = new DateOnly(today.Year, today.Month, 1);
            DateOnly? from = null, to = null;
            if (plan.DateMode != "PastDays" && plan.PastDays is not null || plan.DateMode != "Range" && (plan.FromDate is not null || plan.ToDate is not null)) throw new AiRequestException(AiFailure.InvalidResponse);
            switch (plan.DateMode)
            {
                case "All": break;
                case "Today": from = to = today; break;
                case "Yesterday": from = to = today.AddDays(-1); break;
                case "ThisMonth": from = first; to = first.AddMonths(1).AddDays(-1); break;
                case "LastMonth": from = first.AddMonths(-1); to = first.AddDays(-1); break;
                case "ThisYear": from = new(today.Year, 1, 1); to = new(today.Year, 12, 31); break;
                case "LastYear": from = new(today.Year - 1, 1, 1); to = new(today.Year - 1, 12, 31); break;
                case "PastDays":
                    if (plan.PastDays is not (>= 1 and <= 3650)) throw new AiRequestException(AiFailure.InvalidResponse);
                    from = today.AddDays(1 - plan.PastDays.Value); to = today; break;
                case "Range":
                    from = DateOnly.ParseExact(plan.FromDate!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    to = DateOnly.ParseExact(plan.ToDate!, "yyyy-MM-dd", CultureInfo.InvariantCulture); break;
                default: throw new AiRequestException(AiFailure.InvalidResponse);
            }
            var min = SavedTransactionFilterDefinition.ParseAmount(plan.MinAmount);
            var max = SavedTransactionFilterDefinition.ParseAmount(plan.MaxAmount);
            if ((min.HasValue || max.HasValue) && currency is null) throw new SearchCurrencyRequiredException();
            var criteria = TransactionSearchCriteria.Create(null, from, to, category?.Type ?? plan.CategoryType,
                plan.CategoryId, plan.UncategorizedOnly, plan.Description, currency: currency,
                minAmount: min, maxAmount: max, minAmountExclusive: plan.MinAmountExclusive, maxAmountExclusive: plan.MaxAmountExclusive);
            return new(from?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), to?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                criteria.CategoryId, criteria.CategoryType?.ToString(), criteria.UncategorizedOnly, criteria.DescriptionSearch,
                min?.ToString(CultureInfo.InvariantCulture), max?.ToString(CultureInfo.InvariantCulture), plan.MinAmountExclusive, plan.MaxAmountExclusive);
        }
        catch (SearchCurrencyRequiredException) { throw new ArgumentException("Choose a currency in the regular filters before asking AI for amount limits. Amounts are never converted between currencies."); }
        catch (Exception error) when (error is ArgumentException or FormatException or InvalidOperationException) { throw new AiRequestException(AiFailure.InvalidResponse); }
    }
    public static void ValidateKnownPhrases(string query, AiSearchPlan plan) => AiSearchPhraseChecks.Create(query).Validate(plan);
    private sealed class SearchCurrencyRequiredException : Exception { }
}
