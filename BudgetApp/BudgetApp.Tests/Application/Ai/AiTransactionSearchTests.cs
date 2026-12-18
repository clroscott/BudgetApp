using BudgetApp.Application.Ai;
using BudgetApp.Application.Transactions;

namespace BudgetApp.Tests.Application.Ai;

public sealed class AiTransactionSearchTests
{
    private static readonly AiSearchPlan Default = new("All", null, null, null, null, null, false, null, null, null, false, false, false, false);
    [Theory]
    [InlineData("2024-03-10", "LastMonth", "2024-02-01", "2024-02-29")]
    [InlineData("2026-01-01", "LastMonth", "2025-12-01", "2025-12-31")]
    [InlineData("2026-01-01", "LastYear", "2025-01-01", "2025-12-31")]
    [InlineData("2026-01-01", "Yesterday", "2025-12-31", "2025-12-31")]
    public void ResolvesCalendarDatesInCode(string reference, string mode, string from, string to)
    {
        var result = AiTransactionSearchService.Validate(Default with { DateMode = mode }, [], DateOnly.Parse(reference), null);
        Assert.Equal(from, result.FromDate); Assert.Equal(to, result.ToDate); Assert.True(result.RequiresConfirmation);
    }
    [Fact]
    public void PreservesStrictDecimalLimitsWithoutMoneyRounding()
    {
        var result = AiTransactionSearchService.Validate(Default with { MinAmount = "50.0001", MinAmountExclusive = true, MaxAmount = "99999999999999.9999" }, [], new(2026, 10, 17), "CAD");
        Assert.Equal("50.0001", result.MinAmount); Assert.True(result.MinAmountExclusive); Assert.Equal("99999999999999.9999", result.MaxAmount);
        Assert.Throws<ArgumentException>(() => AiTransactionSearchService.Validate(Default with { MinAmount = "50" }, [], new(2026, 10, 17), null));
    }
    [Fact]
    public void ValidatesModelOutputAndNeverSilentlyDropsUnsupportedConstraints()
    {
        var invalid = new[] {
            Default with { DateMode = "SQL" }, Default with { CategoryId = Guid.NewGuid() },
            Default with { CategoryType = "made up" }, Default with { MinAmount = "NaN" },
            Default with { MinAmount = "50.00001" }, Default with { MinAmountExclusive = true },
            Default with { MinAmount = "60", MaxAmount = "50" }, Default with { MinAmount = "50", MaxAmount = "50", MaxAmountExclusive = true },
            Default with { DateMode = "Range", FromDate = "2026-02-30", ToDate = "2026-03-01" },
            Default with { DateMode = "All", PastDays = 5 }, Default with { DateMode = "PastDays", PastDays = 0 },
            Default with { UncategorizedOnly = true, CategoryType = "Expense" }
        };
        foreach (var plan in invalid) Assert.Equal(AiFailure.InvalidResponse,
            Assert.Throws<AiRequestException>(() => AiTransactionSearchService.Validate(plan, [], new(2026, 10, 17), "CAD")).Failure);
        Assert.Throws<ArgumentException>(() => AiTransactionSearchService.Validate(Default with { Unsupported = true }, [], new(2026, 10, 17), "CAD"));
        Assert.Throws<ArgumentException>(() => AiTransactionSearchService.Validate(Default with { ClarificationNeeded = true }, [], new(2026, 10, 17), "CAD"));
    }
    [Fact]
    public void OrdinaryAndSavedAmountFiltersUseTheSameExactValidation()
    {
        TransactionSearchCriteria.ValidateAmounts(-50.0001m, -50m, true, false);
        Assert.Throws<ArgumentException>(() => TransactionSearchCriteria.ValidateAmounts(50m, 50m, true, false));
        Assert.Throws<ArgumentException>(() => TransactionSearchCriteria.ValidateAmounts(1.00001m, null, false, false));
        Assert.Throws<ArgumentException>(() => TransactionSearchCriteria.ValidateAmounts(null, null, true, false));
        Assert.Equal(-50.0001m, SavedTransactionFilterDefinition.ParseAmount("-50.0001"));
        Assert.Throws<ArgumentException>(() => SavedTransactionFilterDefinition.ParseAmount("1e3"));
    }
    [Fact]
    public void RejectsKnownCalendarAndStrictAmountMisinterpretations()
    {
        Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases("groceries last month", Default with { DateMode = "PastDays", PastDays = 30 }));
        Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases("over $50", Default with { MinAmount = "50", MinAmountExclusive = false }));
        Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases("at most 50", Default with { MaxAmount = "50", MaxAmountExclusive = true }));
        AiTransactionSearchService.ValidateKnownPhrases("over $50 last month", Default with { DateMode = "LastMonth", MinAmount = "50.00", MinAmountExclusive = true });
        AiTransactionSearchService.ValidateKnownPhrases("under -50.0001", Default with { MaxAmount = "-50.0001", MaxAmountExclusive = true });
    }

    [Theory]
    [InlineData("over $1,000", "1000")]
    [InlineData("over $1,000.1250", "1000.125")]
    [InlineData("over -$1,000.0001", "-1000.0001")]
    [InlineData("over $-1,000", "-1000")]
    [InlineData("over +1,000", "1000")]
    [InlineData("over $1,000.", "1000")]
    [InlineData("over $1,000, last month", "1000")]
    public void ValidatesCompleteFormattedNumbers(string query, string expected)
    {
        var plan = Default with { MinAmount = expected, MinAmountExclusive = true, DateMode = "LastMonth" };
        AiTransactionSearchService.ValidateKnownPhrases(query, plan);
        Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases(query, plan with { MinAmount = "1" }));
    }

    [Theory]
    [InlineData("over 1,50")]
    [InlineData("over 1.000,50")]
    [InlineData("over 1,,000")]
    [InlineData("over 12..5")]
    [InlineData("over 1e3")]
    [InlineData("over 1k")]
    [InlineData("over 1 000")]
    [InlineData("over 1\u00a0000")]
    [InlineData("over 1.00001")]
    [InlineData("over 100,000,000,000,000")]
    [InlineData("over 50 or under 10")]
    [InlineData("over 50 but not over 100")]
    [InlineData("not under 50")]
    [InlineData("over 50 and at most 50")]
    public void RejectsMalformedOrUnrepresentableLimitsRatherThanAcceptingAPrefix(string query)
    {
        Assert.Throws<ArgumentException>(() => AiTransactionSearchService.ValidateKnownPhrases(query,
            Default with { MinAmount = "1", MinAmountExclusive = true }));
    }

    [Fact]
    public void RepeatedAndLimitsMustMatchTheStrongestBoundsRegardlessOfOrder()
    {
        var plan = Default with { MinAmount = "100", MinAmountExclusive = true, MaxAmount = "200", MaxAmountExclusive = true };
        foreach (var query in new[] { "over 50 and more than 100 and at most 200 and under 200", "at least 100 and over 100 and under 200 and less than 300" })
        {
            AiTransactionSearchService.ValidateKnownPhrases(query, plan);
            Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases(query, plan with { MinAmount = "50" }));
            Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases(query, plan with { MaxAmountExclusive = false }));
        }
    }

    [Theory]
    [InlineData("description contains \"over 50 last month\"")]
    [InlineData("description contains 'under 10 this month'")]
    [InlineData("description contains “over 50 last month”")]
    [InlineData("description contains ‘over 50 last month’")]
    [InlineData("description contains \"say \\\"over 50\\\" last month\"")]
    public void QuotedDescriptionsAreNotMistakenForFilterInstructions(string query)
    {
        AiTransactionSearchService.ValidateKnownPhrases(query, Default);
    }

    [Fact]
    public void ChecksConditionsOutsideQuotesAndDoesNotTreatContractionsAsOpeningQuotes()
    {
        const string query = "description contains \"over 500 last month\" and over $1,000 this month";
        var plan = Default with { DateMode = "ThisMonth", MinAmount = "1000", MinAmountExclusive = true };
        AiTransactionSearchService.ValidateKnownPhrases(query, plan);
        Assert.Throws<AiRequestException>(() => AiTransactionSearchService.ValidateKnownPhrases(query, plan with { DateMode = "LastMonth" }));
        AiTransactionSearchService.ValidateKnownPhrases("Sam's purchases under 10", Default with { MaxAmount = "10", MaxAmountExclusive = true });
        Assert.Throws<ArgumentException>(() => AiTransactionSearchService.ValidateKnownPhrases("description contains \"unfinished", Default));
    }
}
