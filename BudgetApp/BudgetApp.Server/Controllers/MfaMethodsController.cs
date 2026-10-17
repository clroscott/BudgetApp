using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using BudgetApp.Application.Authentication;
using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using BudgetApp.Server.Configuration;
using System.Security.Cryptography;

namespace BudgetApp.Server.Controllers;

[ApiController, Authorize, Route("api/auth/mfa"), EnableRateLimiting("authentication")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class MfaMethodsController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    LoginVerificationService verification, ApplicationAdministratorAccess administrators) : ControllerBase
{
    [HttpGet]
    [DisableRateLimiting]
    public async Task<IActionResult> Details(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User); if (user is null) return Unauthorized();
        return Ok(new { user = AuthController.ToResponse(user, await administrators.IsDesignatedAsync(user.Id, ct), await administrators.IsOwnerAsync(user.Id, ct)),
            status = await verification.StatusAsync(user, ct), passkeys = await verification.PasskeyListAsync(user),
            browsers = await verification.BrowserListAsync(user, ct), events = await verification.SecurityHistoryAsync(user.Id, ct),
            passkeysAvailable = MfaPasskeyConfiguration.IsAvailable(HttpContext) });
    }
    [HttpPost("authenticator/setup")]
    public Task<IActionResult> SetupAuthenticator(SecurityWrite request, CancellationToken ct) => Run(async user =>
    {
        var binding = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var setup = await verification.BeginAuthenticatorAsync(user.Id, request.CurrentPassword, request.Proof, binding, ct);
        SetBinding("Authenticator", binding); return Ok(setup);
    });
    [HttpPost("authenticator/confirm")]
    public Task<IActionResult> ConfirmAuthenticator(AuthenticatorConfirm request, CancellationToken ct) => Run(async user =>
    {
        var result = await verification.ConfirmAuthenticatorAsync(user.Id, request.EnrollmentId, request.Code, Request.Cookies[BindingName("Authenticator")] ?? "", ct);
        Response.Cookies.Delete(BindingName("Authenticator"));
        return await Saved(result.User, result.Codes, ct);
    });
    [HttpPost("method")]
    public Task<IActionResult> Method(MethodWrite request, CancellationToken ct) => Run(async user =>
        await Saved(await verification.ChangeMethodAsync(user.Id, request.CurrentPassword,
            request.Proof, request.Action, request.Method, request.CredentialId, ct, request.Name), null, ct));
    [HttpPost("passkeys/setup")]
    public Task<IActionResult> SetupPasskey(SecurityWrite request, CancellationToken ct) => Run(async user =>
    {
        if (!MfaPasskeyConfiguration.IsAvailable(HttpContext)) return Problem(statusCode: 400, detail: "Passkeys need an explicitly configured HTTPS origin on this host. Other MFA methods remain available.");
        var binding = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var setup = await verification.BeginPasskeyAsync(user.Id, request.CurrentPassword, request.Proof, binding, HttpContext, ct);
        SetBinding("Passkey", binding); return Ok(setup);
    });
    [HttpPost("passkeys/confirm")]
    public Task<IActionResult> ConfirmPasskey(PasskeyConfirm request, CancellationToken ct) => Run(async user =>
    {
        var enrolled = await verification.ConfirmPasskeyAsync(user.Id, request.EnrollmentId, request.Name, request.CredentialJson,
            Request.Cookies[BindingName("Passkey")] ?? "", HttpContext, ct);
        Response.Cookies.Delete(BindingName("Passkey")); return await Saved(enrolled, null, ct);
    });
    [HttpPost("browsers/revoke")]
    public Task<IActionResult> RevokeBrowser(RevokeBrowser request, CancellationToken ct) => Run(async user =>
    {
        await verification.RevokeBrowsersAsync(user.Id, request.BrowserId, ct); return NoContent();
    });
    private async Task<IActionResult> Saved(ApplicationUser user, string[]? codes, CancellationToken ct)
    {
        var session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        await signIn.SignInWithClaimsAsync(user, session.Properties?.IsPersistent == true, [new Claim("amr", "mfa")]);
        return Ok(new { user = AuthController.ToResponse(user, await administrators.IsDesignatedAsync(user.Id, ct), await administrators.IsOwnerAsync(user.Id, ct)),
            verification = await verification.StatusAsync(user, ct), recoveryCodes = codes });
    }
    private async Task<IActionResult> Run(Func<ApplicationUser, Task<IActionResult>> work)
    {
        var user = await users.GetUserAsync(User); if (user is null) return Unauthorized();
        try { return await work(user); }
        catch (VerificationException error) { return Problem(statusCode: error.RateLimited ? 429 : 400, title: "Security action unavailable", detail: error.Message); }
    }
    private static string BindingName(string kind) => $"__Host-BudgetApp.{kind}Setup";
    private void SetBinding(string kind, string value) => Response.Cookies.Append(BindingName(kind), value,
        new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", MaxAge = TimeSpan.FromMinutes(10) });
}
public sealed record SecurityWrite([param: Required, StringLength(128)] string CurrentPassword, VerificationProof? Proof = null);
public sealed record AuthenticatorConfirm(Guid EnrollmentId, [param: Required, RegularExpression("^[0-9]{6}$")] string Code);
public sealed record MethodWrite([param: Required, StringLength(128)] string CurrentPassword, [param: Required] VerificationProof Proof,
    [param: Required, StringLength(20)] string Action, [param: Required, StringLength(20)] string Method, [param: StringLength(1500)] string? CredentialId = null,
    [param: StringLength(80)] string? Name = null);
public sealed record PasskeyConfirm(Guid EnrollmentId, [param: Required, StringLength(80)] string Name, [param: Required, StringLength(20000)] string CredentialJson);
public sealed record RevokeBrowser(Guid? BrowserId);
