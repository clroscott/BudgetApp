using BudgetApp.Application.Ai;
using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BudgetApp.Infrastructure.Ai;

public sealed record LocalAiSettings(bool Enabled, bool RequestedEnabled, bool ServerBlocked, string Model, string Version);

// Deliberately uncached: all backend processes read the same durable switch.
public sealed class LocalAiSettingsService(BudgetAppDbContext db, LocalAiOptions options) : IAiAvailability
{
    public async Task<LocalAiSettings> GetAsync(CancellationToken ct)
    {
        var state = await db.ApplicationAdministrationStates.AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        var requested = state.AiEnabled ?? options.Enabled;
        return new(requested && !options.ForceDisabled, requested, options.ForceDisabled, options.Model, state.AiSettingsVersion);
    }
    public async Task<AiAvailability> GetAvailabilityAsync(CancellationToken ct)
    {
        var settings = await GetAsync(ct);
        return new(settings.Enabled, settings.Version);
    }
    internal async Task RequireChangeAsync(bool enabled, string version, CancellationToken ct)
    {
        var current = await GetAsync(ct);
        if (current.Version != version) throw new AdministrationException(409, "AI settings changed. Refresh and review the change again.");
        if (current.RequestedEnabled == enabled) throw new AdministrationException(400, "AI already has that setting. Refresh its status.");
        if (!enabled) return; // An unavailable or misconfigured model never prevents turning AI off.
        if (options.ForceDisabled) throw new AdministrationException(409, "AI is blocked by server configuration. The server operator must remove that block first.");
        try { options.Validate(); }
        catch (InvalidOperationException) { throw new AdministrationException(409, "The local AI configuration is invalid. Ask the server operator to check the model, port and timeout."); }
    }
}
