using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using BudgetApp.Application.Accounts;
using BudgetApp.Application.Ai;
using BudgetApp.Application.Households;
using BudgetApp.Application.Imports;
using BudgetApp.Infrastructure.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BudgetApp.Server.Controllers;

[ApiController, Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AiColumnMappingController(AiColumnMappingService service, IAiColumnMappingClient client,
    ILogger<AiColumnMappingController> logger, LocalAiSettingsService settings, AiTransactionSearchService search) : ControllerBase
{
    [HttpPost("api/households/{householdId:guid}/ai/column-mapping"), EnableRateLimiting("aiMapping")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<AiMappingSuggestion>> Suggest(Guid householdId, SuggestAiColumnMappingRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        try
        {
            var result = await service.SuggestAsync(householdId, userId, request.AccountId, request.Headers, cancellationToken);
            logger.LogInformation("User {UserId} requested an AI mapping suggestion in household {HouseholdId}; no records changed", userId, householdId);
            return Ok(result);
        }
        catch (Exception error) when (error is AiRequestException or HouseholdAccessDeniedException or AccountNotFoundException or TransactionImportRejectedException or ArgumentException)
        {
            return Rejected(error);
        }
    }

    [HttpGet("api/admin/ai/settings"), Authorize(Policy = "ApplicationAdministrator")]
    public async Task<ActionResult<LocalAiSettings>> Settings(CancellationToken cancellationToken) =>
        Ok(await settings.GetAsync(cancellationToken));

    [HttpPost("api/households/{householdId:guid}/ai/transaction-search"), EnableRateLimiting("aiMapping")]
    [RequestSizeLimit(4 * 1024)]
    public async Task<ActionResult<AiSearchSuggestion>> Search(Guid householdId, AiSearchRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        try { return Ok(await search.SuggestAsync(householdId, userId, request.Query, request.Currency, ct)); }
        catch (Exception error) when (error is AiRequestException or HouseholdAccessDeniedException or ArgumentException) { return Rejected(error); }
    }

    // A separate read keeps the off switch usable even when this probe fails.
    [HttpGet("api/admin/ai/status"), Authorize(Policy = "ApplicationAdministrator")]
    public async Task<ActionResult<AiModelStatus>> Status(CancellationToken cancellationToken)
    {
        try { return Ok(await client.GetStatusAsync(cancellationToken)); }
        catch (AiRequestException error) { return Rejected(error); }
    }

    private ObjectResult Rejected(Exception error)
    {
        var status = error switch
        {
            HouseholdAccessDeniedException => 403,
            AccountNotFoundException => 404,
            AiRequestException { Failure: AiFailure.Busy } => 429,
            AiRequestException { Failure: AiFailure.InvalidResponse } => 502,
            AiRequestException { Failure: AiFailure.Timeout } => 504,
            AiRequestException => 503,
            _ => 400
        };
        if (status == 429) Response.Headers.RetryAfter = "5";
        logger.LogInformation("AI mapping request rejected: {FailureType}", error is AiRequestException ai ? ai.Failure.ToString() : error.GetType().Name);
        return Problem(statusCode: status, title: "AI suggestion unavailable", detail: error.Message);
    }
}

public sealed record SuggestAiColumnMappingRequest(
    Guid AccountId,
    [param: Required, MinLength(1), MaxLength(AiColumnMappingValidator.MaxHeaders)] string[] Headers);
public sealed record AiSearchRequest([param: Required, StringLength(500)] string Query, [param: StringLength(3)] string? Currency = null);
