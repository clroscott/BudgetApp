using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using BudgetApp.Application.Categories;
using BudgetApp.Application.Households;
using BudgetApp.Application.Transactions;
using BudgetApp.Domain.Transactions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BudgetApp.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/households/{householdId:guid}/transactions")]
public sealed class TransactionsController(
    TransactionManagementService transactionManagementService,
    TransactionCsvExportService transactionCsvExportService,
    ILogger<TransactionsController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TransactionListResult>> List(
        Guid householdId,
        [FromQuery] Guid? accountId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? categoryType,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool uncategorizedOnly,
        [FromQuery] string? description,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] string? budgetInclusion = null, [FromQuery] string? currency = null,
        [FromQuery] bool spendingOnly = false,
        [FromQuery] decimal? minAmount = null, [FromQuery] decimal? maxAmount = null,
        [FromQuery] bool minAmountExclusive = false, [FromQuery] bool maxAmountExclusive = false)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await transactionManagementService.ListAsync(
                householdId,
                userId,
                accountId,
                fromDate,
                toDate,
                categoryType,
                categoryId,
                uncategorizedOnly,
                description,
                page,
                cancellationToken, budgetInclusion, currency, spendingOnly, minAmount, maxAmount, minAmountExclusive, maxAmountExclusive));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return MapException(exception);
        }
    }

    [HttpGet("export.csv")]
    public async Task<IActionResult> ExportCsv(
        Guid householdId,
        [FromQuery] Guid? accountId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? categoryType,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool uncategorizedOnly,
        [FromQuery] string? description,
        CancellationToken cancellationToken,
        [FromQuery] string? budgetInclusion = null, [FromQuery] string? currency = null,
        [FromQuery] bool spendingOnly = false,
        [FromQuery] decimal? minAmount = null, [FromQuery] decimal? maxAmount = null,
        [FromQuery] bool minAmountExclusive = false, [FromQuery] bool maxAmountExclusive = false)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var export = await transactionCsvExportService.ExportAsync(
                householdId,
                userId,
                accountId,
                fromDate,
                toDate,
                categoryType,
                categoryId,
                uncategorizedOnly,
                description,
                cancellationToken, budgetInclusion, currency, spendingOnly, minAmount, maxAmount, minAmountExclusive, maxAmountExclusive);
            logger.LogInformation(
                "User {UserId} exported {TransactionCount} visible transactions " +
                "from household {HouseholdId}",
                userId,
                export.TransactionCount,
                householdId);
            return File(export.Content, "text/csv; charset=utf-8", export.FileName);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return MapException(exception);
        }
    }

    [HttpPut("{transactionId:guid}")]
    public async Task<IActionResult> Update(
        Guid householdId,
        Guid transactionId,
        UpdateTransactionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            await transactionManagementService.UpdateAsync(
                householdId,
                userId,
                transactionId,
                request.CategoryId,
                request.TransactionDate,
                request.PostedDate,
                request.Amount,
                request.Description,
                request.MerchantName,
                request.Notes,
                request.IsExcludedFromBudget,
                cancellationToken, request.UpdatedAtUtc);
            logger.LogInformation(
                "User {UserId} updated transaction {TransactionId} in household {HouseholdId}",
                userId,
                transactionId,
                householdId);
            return NoContent();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Title = "Transaction changed elsewhere", Detail = "Reload before saving." });
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return MapException(exception);
        }
    }

    [HttpPut("{transactionId:guid}/budget-inclusion")]
    public async Task<IActionResult> UpdateBudgetInclusion(
        Guid householdId, Guid transactionId, UpdateBudgetInclusionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try
        {
            await transactionManagementService.UpdateBudgetInclusionAsync(
                householdId, userId, transactionId, request.IncludeInHouseholdBudget,
                request.IncludeInPersonalBudget, request.UpdatedAtUtc, cancellationToken);
            return NoContent();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Title = "Transaction changed elsewhere", Detail = "Reload before saving." });
        }
        catch (Exception exception) when (IsExpected(exception)) { return MapException(exception); }
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private static bool IsExpected(Exception exception) =>
        exception is HouseholdAccessDeniedException or
            TransactionNotFoundException or
            CategoryNotFoundException or
            ArgumentException or
            InvalidOperationException;

    private ObjectResult MapException(Exception exception)
    {
        var (status, title) = exception switch
        {
            TransactionConflictException => (StatusCodes.Status409Conflict, "Transaction changed elsewhere"),
            HouseholdAccessDeniedException =>
                (StatusCodes.Status403Forbidden, "Household access denied"),
            TransactionNotFoundException =>
                (StatusCodes.Status404NotFound, "Transaction not found"),
            CategoryNotFoundException =>
                (StatusCodes.Status400BadRequest, "Category not found"),
            _ => (StatusCodes.Status400BadRequest, "Transaction change was rejected")
        };

        return StatusCode(status, new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exception.Message
        });
    }
}

public sealed record UpdateTransactionRequest(
    Guid? CategoryId,
    DateOnly TransactionDate,
    DateOnly? PostedDate,
    decimal Amount,
    [param: Required, StringLength(Transaction.DescriptionMaxLength, MinimumLength = 1)]
    string Description,
    [param: StringLength(Transaction.MerchantNameMaxLength)] string? MerchantName,
    [param: StringLength(Transaction.NotesMaxLength)] string? Notes,
    bool? IsExcludedFromBudget,
    DateTimeOffset? UpdatedAtUtc = null);

public sealed record UpdateBudgetInclusionRequest(
    bool? IncludeInHouseholdBudget, bool IncludeInPersonalBudget,
    DateTimeOffset UpdatedAtUtc);
