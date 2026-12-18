using BudgetApp.Application.Ai;

namespace BudgetApp.Tests.Application.Ai;

public sealed class AiColumnMappingValidatorTests
{
    private static readonly string[] Headers = ["Date", "Description", "Debit", "Credit", "Amount", "Balance"];
    [Fact]
    public void SplitMapping_RemainsAdvisory_AndCombinedMappingIsSupported()
    {
        var split = AiColumnMappingValidator.Validate(Headers, new("Date", "Description", "Debit", "Credit", null));
        Assert.True(split.IsComplete); Assert.True(split.RequiresConfirmation); Assert.Equal("ReviewRequired", Assert.Single(split.Warnings).Code);
        Assert.True(AiColumnMappingValidator.Validate(Headers, new("Date", "Description", null, null, "Amount")).IsComplete);
    }
    [Theory]
    [InlineData("invented", null, null, "Amount")]
    [InlineData("date", null, null, "Amount")]
    [InlineData("Date", "Debit", "Credit", "Amount")]
    [InlineData("Date", null, null, "Description")]
    [InlineData("Date", null, null, "Balance")]
    public void RejectsInventedCaseChangedReusedConflictingAndBalanceAssignments(string date, string? debit, string? credit, string? amount)
    {
        var error = Assert.Throws<AiRequestException>(() => AiColumnMappingValidator.Validate(Headers, new(date, "Description", debit, credit, amount)));
        Assert.Equal(AiFailure.InvalidResponse, error.Failure);
    }
    [Fact]
    public void AmbiguousDate_IsCleared_NotSilentlyChosen()
    {
        var result = AiColumnMappingValidator.Validate(["Date A", "Date B", "Description", "Amount"], new("Date A", "Description", null, null, "Amount"));
        Assert.Null(result.Mapping.DateColumn); Assert.False(result.IsComplete);
        Assert.Contains(result.Warnings, warning => warning.Code == "AmbiguousDate");
    }
    [Fact]
    public void MissingFields_AreIncomplete_NotInvented()
    {
        var result = AiColumnMappingValidator.Validate(["Reference"], new(null, null, null, null, null));
        Assert.False(result.IsComplete); Assert.True(result.RequiresConfirmation); Assert.Equal(4, result.Warnings.Count);
    }
    [Fact]
    public void RejectsUnboundedEmptyDuplicateAndControlCharacterInputs()
    {
        foreach (var invalid in new string[][] { [], [" "], ["Date", " date "], ["Date\n"], [new('x', 129)], Enumerable.Range(0, 33).Select(i => $"Column{i}").ToArray(), Enumerable.Range(0, 12).Select(i => new string('x', 100) + i).ToArray(), [null!] })
            Assert.Throws<ArgumentException>(() => AiColumnMappingValidator.ValidateHeaders(invalid));
        Assert.Throws<ArgumentException>(() => AiColumnMappingValidator.ValidateHeaders(null));
    }
}
