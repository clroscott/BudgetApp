namespace BudgetApp.Server.Security;

public static class TrustedBrowserCookie
{
    public const string Name = "__Host-BudgetApp.TrustedBrowser";
    public static void Write(HttpResponse response, string value) => response.Cookies.Append(Name, value, new()
    {
        Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true,
        MaxAge = TimeSpan.FromDays(30)
    });
}
