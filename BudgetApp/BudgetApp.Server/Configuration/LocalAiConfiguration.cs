using BudgetApp.Application.Ai;
using BudgetApp.Infrastructure.Ai;

namespace BudgetApp.Server.Configuration;

public static class LocalAiConfiguration
{
    public static void Register(IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("Ai").Get<LocalAiOptions>() ?? new();
        // Validate at enable/use time, not startup: a saved off choice must remain
        // usable even when the initial AI config is on but its model/port is bad.
        services.AddSingleton(options);
        services.AddSingleton<LocalAiRequestGate>();
        services.AddHttpClient<OllamaColumnMappingClient>(http => http.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseProxy = false,
                ConnectTimeout = TimeSpan.FromSeconds(5), MaxConnectionsPerServer = 1
            });
        services.AddScoped<IAiColumnMappingClient>(provider => provider.GetRequiredService<OllamaColumnMappingClient>());
        services.AddScoped<AiColumnMappingService>();
        services.AddScoped<LocalAiSettingsService>();
        services.AddScoped<IAiAvailability>(provider => provider.GetRequiredService<LocalAiSettingsService>());
        services.AddScoped<IAiTransactionSearchClient, OllamaTransactionSearchClient>();
        services.AddScoped<AiTransactionSearchService>();
    }
}
