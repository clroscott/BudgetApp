using BudgetApp.Domain.Transactions;

namespace BudgetApp.Application.Transactions;

public interface ITransactionRepository
{
    Task<TransactionQueryResult> ListVisibleAsync(
        Guid householdId,
        Guid userId,
        Guid? accountId,
        DateOnly? fromDate,
        DateOnly? toDate,
        BudgetApp.Domain.Categories.CategoryType? categoryType,
        Guid? categoryId,
        bool uncategorizedOnly,
        string? descriptionSearch,
        int skip,
        int take,
        CancellationToken cancellationToken,
        string? budgetInclusion = null, string? currency = null, bool spendingOnly = false,
        decimal? minAmount = null, decimal? maxAmount = null, bool minAmountExclusive = false, bool maxAmountExclusive = false);

    Task<IReadOnlyList<TransactionExportRecord>> ListVisibleForExportAsync(
        Guid householdId,
        Guid userId,
        TransactionSearchCriteria criteria,
        CancellationToken cancellationToken);

    Task<TransactionAccessRecord?> GetForUpdateAsync(
        Guid householdId,
        Guid transactionId,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed record TransactionAccessRecord(
    Transaction Transaction,
    bool IsPersonalAccount,
    Guid? AccountOwnerUserId);
