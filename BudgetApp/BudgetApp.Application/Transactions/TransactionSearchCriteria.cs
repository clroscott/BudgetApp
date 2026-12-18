using BudgetApp.Domain.Categories;

namespace BudgetApp.Application.Transactions;

public sealed record TransactionSearchCriteria(
    Guid? AccountId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    CategoryType? CategoryType,
    Guid? CategoryId,
    bool UncategorizedOnly,
    string? DescriptionSearch,
    string? BudgetInclusion = null,
    string? Currency = null,
    bool SpendingOnly = false, decimal? MinAmount = null, decimal? MaxAmount = null,
    bool MinAmountExclusive = false, bool MaxAmountExclusive = false)
{
    public static TransactionSearchCriteria Create(
        Guid? accountId,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? categoryType,
        Guid? categoryId,
        bool uncategorizedOnly,
        string? descriptionSearch,
        string? budgetInclusion = null, string? currency = null, bool spendingOnly = false,
        decimal? minAmount = null, decimal? maxAmount = null, bool minAmountExclusive = false, bool maxAmountExclusive = false)
    {
        if (fromDate > toDate)
        {
            throw new ArgumentException("From date cannot be after to date.");
        }
        ValidateAmounts(minAmount, maxAmount, minAmountExclusive, maxAmountExclusive);

        CategoryType? parsedCategoryType = null;
        if (!string.IsNullOrWhiteSpace(categoryType))
        {
            if (!Enum.TryParse<CategoryType>(categoryType.Trim(), ignoreCase: true, out var parsed) ||
                !Enum.IsDefined(parsed))
            {
                throw new ArgumentException(
                    "Category type is not supported.",
                    nameof(categoryType));
            }

            parsedCategoryType = parsed;
        }

        var normalizedDescriptionSearch = string.IsNullOrWhiteSpace(descriptionSearch)
            ? null
            : descriptionSearch.Trim();
        if (normalizedDescriptionSearch?.Length > 250)
        {
            throw new ArgumentException(
                "Description search cannot exceed 250 characters.",
                nameof(descriptionSearch));
        }

        var inclusion = string.IsNullOrWhiteSpace(budgetInclusion) ? null :
            new[] { "Household", "Personal", "PersonalAndHousehold", "NotIncluded" }
                .FirstOrDefault(value => value.Equals(budgetInclusion, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("Budget inclusion is not supported.");
        var normalizedCurrency = string.IsNullOrWhiteSpace(currency) ? null :
            BudgetApp.Application.Finance.CurrencyCatalog.NormalizeSupported(currency);
        return new TransactionSearchCriteria(
            accountId,
            fromDate,
            toDate,
            parsedCategoryType,
            categoryId,
            uncategorizedOnly,
            normalizedDescriptionSearch, inclusion, normalizedCurrency, spendingOnly, minAmount, maxAmount, minAmountExclusive, maxAmountExclusive);
    }

    public static void ValidateAmounts(decimal? min, decimal? max, bool minExclusive, bool maxExclusive)
    {
        const decimal limit = 99999999999999.9999m;
        if (new[] { min, max }.Any(value => value is { } amount && (amount < -limit || amount > limit || decimal.Round(amount, 4) != amount)))
            throw new ArgumentException("Amount limits must fit 14 whole digits and at most four decimal places.");
        if (minExclusive && min is null || maxExclusive && max is null)
            throw new ArgumentException("Choose an amount for each strict limit.");
        if (min > max || min.HasValue && min == max && (minExclusive || maxExclusive))
            throw new ArgumentException("The amount range is empty or reversed.");
    }
}
