using Microsoft.AspNetCore.Identity;

namespace BudgetApp.Server.Configuration;

public static class MfaPasskeyConfiguration
{
    public static bool IsAvailable(HttpContext http)
    {
        var configured = http.RequestServices.GetRequiredService<IConfiguration>()["Passkeys:Origin"];
        var origin = $"{http.Request.Scheme}://{http.Request.Host}";
        if (!string.IsNullOrEmpty(configured)) return string.Equals(configured.TrimEnd('/'), origin, StringComparison.Ordinal);
        var environment = http.RequestServices.GetRequiredService<IHostEnvironment>();
        return (environment.IsDevelopment() || environment.IsEnvironment("Testing")) &&
            (http.Request.Host.Host == "localhost" || System.Net.IPAddress.TryParse(http.Request.Host.Host, out var address) && System.Net.IPAddress.IsLoopback(address));
    }
    public static void Register(IServiceCollection services, IConfiguration configuration)
    {
        var configured = configuration["Passkeys:Origin"];
        Uri? origin = null;
        if (!string.IsNullOrWhiteSpace(configured) && (!Uri.TryCreate(configured, UriKind.Absolute, out origin) ||
            origin.Scheme != "https" || origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment) || !string.IsNullOrEmpty(origin.UserInfo)))
            throw new InvalidOperationException("Passkeys:Origin must be one exact HTTPS origin, without a path, query or credentials.");
        services.Configure<IdentityPasskeyOptions>(options =>
        {
            options.ServerDomain = origin?.Host;
            options.UserVerificationRequirement = "required";
            options.AuthenticatorTimeout = TimeSpan.FromMinutes(5);
            options.ValidateOrigin = context => ValueTask.FromResult(IsAvailable(context.HttpContext) &&
                string.Equals(context.Origin, $"{context.HttpContext.Request.Scheme}://{context.HttpContext.Request.Host}", StringComparison.Ordinal));
        });
    }
}
