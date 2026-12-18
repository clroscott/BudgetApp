namespace BudgetApp.Application.Ai;

public sealed record AiColumnMapping(string? DateColumn, string? DescriptionColumn,
    string? DebitColumn, string? CreditColumn, string? AmountColumn);
public sealed record AiMappingWarning(string Code, string Message);
public sealed record AiMappingSuggestion(AiColumnMapping Mapping, bool IsComplete,
    IReadOnlyList<AiMappingWarning> Warnings)
{
    public bool RequiresConfirmation => true;
}
public sealed record AiModelStatus(bool Enabled, string Provider, string Model, bool? Installed);
public sealed record AiAvailability(bool Enabled, string Version);
public interface IAiAvailability
{
    Task<AiAvailability> GetAvailabilityAsync(CancellationToken cancellationToken);
}

// No general-purpose prompt, tools, SQL, file system or financial write interface.
public interface IAiColumnMappingClient
{
    Task<AiColumnMapping> SuggestAsync(IReadOnlyList<string> headers, CancellationToken cancellationToken);
    Task<AiModelStatus> GetStatusAsync(CancellationToken cancellationToken);
}
public enum AiFailure { Disabled, Busy, Unavailable, Timeout, InvalidResponse }
public sealed class AiRequestException(AiFailure failure) : Exception(failure switch
{
    AiFailure.Disabled => "AI suggestions are disabled. Regular search and import mapping remain available.",
    AiFailure.Busy => "Local AI is busy. Try again later; nothing was saved.",
    AiFailure.Timeout => "Local AI did not respond in time. Map columns manually or explicitly try again.",
    AiFailure.InvalidResponse => "AI returned an unusable suggestion. Use the regular controls or explicitly try again.",
    _ => "Local AI is unavailable. Check Ollama and the configured model, or map columns manually."
})
{
    public AiFailure Failure { get; } = failure;
}
