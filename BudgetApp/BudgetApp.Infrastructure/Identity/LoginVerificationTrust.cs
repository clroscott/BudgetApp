using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace BudgetApp.Infrastructure.Identity;

public sealed partial class LoginVerificationService
{
    public sealed record TrustedBrowser(Guid Id, string Name, string Hash, string Stamp, DateTimeOffset CreatedAtUtc, DateTimeOffset ExpiresAtUtc);
    public sealed record TrustedBrowserSummary(Guid Id, string Name, DateTimeOffset CreatedAtUtc, DateTimeOffset ExpiresAtUtc);
    private async Task<TrustedBrowser[]> BrowsersAsync(Guid id, CancellationToken ct) =>
        (Read<TrustedBrowser[]>((await TokenAsync(id, "TrustedBrowsers", ct))?.Value) ?? [])
            .Where(x => x.ExpiresAtUtc > clock.GetUtcNow()).ToArray();
    public async Task<TrustedBrowserSummary[]> BrowserListAsync(ApplicationUser user, CancellationToken ct) =>
        (await BrowsersAsync(user.Id, ct)).Where(x => x.Stamp == user.SecurityStamp)
            .Select(x => new TrustedBrowserSummary(x.Id, x.Name, x.CreatedAtUtc, x.ExpiresAtUtc)).ToArray();
    public async Task<string> TrustBrowserAsync(Guid id, string expectedStamp, string name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80) throw Unavailable();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LockUserAsync(id, ct);
        if (user is null || user.SecurityStamp != expectedStamp || !user.TwoFactorEnabled || await users.IsLockedOutAsync(user)) throw Unavailable();
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); var now = clock.GetUtcNow();
        var browser = new TrustedBrowser(Guid.NewGuid(), name.Trim(), TrustHash(secret), user.SecurityStamp!, now, now.AddDays(30));
        var current = (await BrowsersAsync(id, ct)).Where(x => x.Stamp == user.SecurityStamp).TakeLast(9);
        await StoreAsync(id, "TrustedBrowsers", current.Append(browser).ToArray(), ct);
        await RecordSecurityAsync(id, "BrowserTrusted", ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        await NotifyMethodChangeAsync(user, "A browser was trusted for 30 days. Revoke unrecognized browsers in Account settings.", ct);
        return $"{browser.Id:N}.{secret}";
    }
    public async Task<Guid?> CheckTrustedBrowserAsync(Guid id, string? cookie, CancellationToken ct)
    {
        if (cookie is null || cookie.Length != 97 || cookie[32] != '.' || !Guid.TryParseExact(cookie[..32], "N", out var browserId)) return null;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (user is null || !user.EmailConfirmed || !user.TwoFactorEnabled || await users.IsLockedOutAsync(user)) return null;
        var browser = (await BrowsersAsync(id, ct)).SingleOrDefault(x => x.Id == browserId && x.Stamp == user.SecurityStamp);
        return browser is not null && FixedEquals(browser.Hash, TrustHash(cookie[33..])) ? browserId : null;
    }
    public async Task<bool> IsTrustedSessionCurrentAsync(Guid id, Guid browserId, string stamp, CancellationToken ct) =>
        (await BrowsersAsync(id, ct)).Any(x => x.Id == browserId && x.Stamp == stamp);
    public async Task RevokeBrowsersAsync(Guid id, Guid? browserId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await LockUserAsync(id, ct) ?? throw Unavailable();
        await StoreAsync(id, "TrustedBrowsers", (await BrowsersAsync(id, ct)).Where(x => browserId is not null && x.Id != browserId).ToArray(), ct);
        await RecordSecurityAsync(id, browserId is null ? "AllBrowsersRevoked" : "BrowserRevoked", ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        await NotifyMethodChangeAsync(user, "Browser trust was revoked. Password and enrolled verification methods have not changed.", ct);
    }
    private static string TrustHash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
