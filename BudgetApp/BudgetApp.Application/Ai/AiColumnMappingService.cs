using BudgetApp.Application.Accounts;
using BudgetApp.Application.Households;
using BudgetApp.Application.Imports;

namespace BudgetApp.Application.Ai;

public sealed class AiColumnMappingService(IAiColumnMappingClient client,
    HouseholdAuthorizationService authorization, IAccountRepository accounts, IAiAvailability availability)
{
    public async Task<AiMappingSuggestion> SuggestAsync(Guid householdId, Guid userId,
        Guid accountId, IReadOnlyList<string> headers, CancellationToken cancellationToken)
    {
        await RequirePermission(householdId, userId, accountId, cancellationToken);
        var before = await availability.GetAvailabilityAsync(cancellationToken);
        if (!before.Enabled) throw new AiRequestException(AiFailure.Disabled);
        AiColumnMappingValidator.ValidateHeaders(headers);
        // Snapshot caller-owned input before awaiting an external provider.
        var suppliedHeaders = headers.ToArray();
        var mapping = await client.SuggestAsync(suppliedHeaders, cancellationToken);
        // A long inference must not return account-scoped data after permission loss.
        await RequirePermission(householdId, userId, accountId, cancellationToken);
        var after = await availability.GetAvailabilityAsync(cancellationToken);
        if (!after.Enabled || before.Version != after.Version) throw new AiRequestException(AiFailure.Disabled);
        return AiColumnMappingValidator.Validate(suppliedHeaders, mapping);
    }

    private async Task RequirePermission(Guid householdId, Guid userId, Guid accountId, CancellationToken ct)
    {
        var role = await authorization.RequireViewAsync(householdId, userId, ct);
        var account = (await accounts.ListVisibleAsync(householdId, userId, ct)).SingleOrDefault(account => account.Id == accountId)
            ?? throw new AccountNotFoundException();
        TransactionImportService.RequireImportPermission(account, role, userId);
    }
}
