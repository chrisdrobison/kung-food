using System.Security.Claims;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>
/// Signs in with Google, or links Google to the signed-in account. Each flow is a pair of top-level
/// browser navigations: one starts it and Google answers to the callback, which sends the browser to
/// the other to finish it. A refusal answers a problem, except to a browser navigation (one that accepts
/// HTML), which is redirected to <c>/sign-in</c> or <c>/account</c> with <c>?problem=&lt;slug&gt;</c>.
/// </summary>
[ApiController]
[Route("/api/auth/google")]
public sealed class GoogleController(
    IMessageBus bus,
    SignInManager<SessionAccount> signIn,
    ExternalProviders providers
) : ControllerBase
{
    /// <summary>Sends the browser to Google to sign in. A first sign-in creates an account.</summary>
    /// <param name="returnUrl">A path on this site to land on afterwards. Anything else is ignored and the site root is used.</param>
    /// <param name="reauthenticate">Signing in again: Google is asked for its account chooser with the signed-in account's email as the hint. Ignored when nobody is signed in.</param>
    /// <response code="302">To Google's sign-in page.</response>
    /// <response code="404">Google sign-in is not set up on this server.</response>
    [HttpGet("sign-in", Name = "BeginGoogleSignIn")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public Task<ActionResult> BeginSignIn(
        string? returnUrl,
        bool reauthenticate,
        CancellationToken cancellationToken
    ) => Begin(returnUrl, reauthenticate, null, cancellationToken);

    /// <summary>Sends the browser to Google to sign in, carrying the token of a household invitation or a sign-up invite to the callback. A first sign-in creates an account that joins that household, or one with a household of its own. The token is in the form, never in the address.</summary>
    /// <param name="returnUrl">A path on this site to land on afterwards. Anything else is ignored and the site root is used.</param>
    /// <param name="invitation">The token of the invitation the person opened.</param>
    /// <response code="302">To Google's sign-in page.</response>
    /// <response code="404">Google sign-in is not set up on this server.</response>
    [HttpPost("sign-in", Name = "BeginGoogleSignInWithInvitation")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public Task<ActionResult> BeginSignInWithInvitation(
        [FromForm] string? returnUrl,
        [FromForm] string? invitation,
        CancellationToken cancellationToken
    ) => Begin(returnUrl, false, invitation, cancellationToken);

    private async Task<ActionResult> Begin(
        string? returnUrl,
        bool reauthenticate,
        string? invitation,
        CancellationToken cancellationToken
    )
    {
        if (!providers.Google)
            return NotConfigured(linking: false);

        var properties = signIn.ConfigureExternalAuthenticationProperties(
            GoogleSignIn.Scheme,
            Url.RouteUrl("FinishGoogleSignIn", new { returnUrl = Local(returnUrl) })
        );
        if (!string.IsNullOrEmpty(invitation))
            properties.Items[GoogleSignIn.InvitationItem] = invitation;
        if (
            reauthenticate
            && User.FindAccountId() is { } accountId
            && await bus.InvokeAsync<Result<Account>>(new GetAccount(accountId), cancellationToken)
                is { IsSuccess: true } read
        )
            properties.Items[GoogleSignIn.LoginHintItem] = read.Value.Email;

        return Challenge(properties, GoogleSignIn.Scheme);
    }

    /// <summary>Finishes a Google sign-in once the callback has checked Google's answer, and signs the account in.</summary>
    /// <param name="returnUrl">The path chosen when the sign-in began.</param>
    /// <response code="302">To <c>returnUrl</c>, with the session cookie set.</response>
    /// <response code="400">Google's answer was missing or not complete, or Google did not vouch for the email.</response>
    /// <response code="403">An admin has disabled the account, the server is invite only and a new account came with no invitation, or a sign-up invite is for another email address.</response>
    /// <response code="404">Google sign-in is not set up on this server, or the invitation cannot be used.</response>
    /// <response code="409">An account already uses Google's email. Sign in another way and link Google from there.</response>
    [HttpGet("sign-in/complete", Name = "FinishGoogleSignIn")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> FinishSignIn(
        string? returnUrl,
        CancellationToken cancellationToken
    )
    {
        if (!providers.Google)
            return NotConfigured(linking: false);

        var info = await signIn.GetExternalLoginInfoAsync();
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null)
            return Refuse(
                Problems.ExternalSignInFailed,
                "There is no Google sign-in to finish.",
                linking: false
            );

        var email = info.Principal.FindFirstValue("email");
        var verified =
            bool.TryParse(info.Principal.FindFirstValue("email_verified"), out var v) && v;
        var signedIn = await bus.InvokeAsync<Result<Account>>(
            new SignInWithExternalLogin(
                GoogleSignIn.Provider,
                info.ProviderKey,
                email,
                verified,
                info.Principal.FindFirstValue("name"),
                info.AuthenticationProperties is { } carried
                && carried.Items.TryGetValue(GoogleSignIn.InvitationItem, out var invitation)
                    ? invitation
                    : null
            ),
            cancellationToken
        );
        if (signedIn.IsFailed)
            return Refused(signedIn, linking: false);

        var session = signedIn.Value.ToSession();
        if (!await signIn.CanSignInAsync(session))
            return Refuse(Problems.AccountDisabled, Problems.AccountDisabled.Title, linking: false);

        await signIn.SignInAsync(session, isPersistent: true);
        return LocalRedirect(Local(returnUrl));
    }

    /// <summary>Sends the browser to Google to link a Google identity to the signed-in account.</summary>
    /// <param name="returnUrl">A path on this site to land on afterwards. Anything else is ignored and the site root is used.</param>
    /// <response code="302">To Google's sign-in page.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">Google sign-in is not set up on this server.</response>
    [HttpGet("link", Name = "BeginGoogleLink")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public ActionResult BeginLink(string? returnUrl)
    {
        if (!providers.Google)
            return NotConfigured(linking: true);

        var properties = signIn.ConfigureExternalAuthenticationProperties(
            GoogleSignIn.Scheme,
            Url.RouteUrl("FinishGoogleLink", new { returnUrl = Local(returnUrl) }),
            User.AccountId().ToString()
        );
        return Challenge(properties, GoogleSignIn.Scheme);
    }

    /// <summary>Finishes linking once the callback has checked Google's answer. Afterwards either way in reaches this account.</summary>
    /// <param name="returnUrl">The path chosen when the link began.</param>
    /// <response code="302">To <c>returnUrl</c>.</response>
    /// <response code="400">Google's answer was missing, not complete, or began for another account.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">Google sign-in is not set up on this server.</response>
    /// <response code="409">That Google identity is already linked to another account.</response>
    [HttpGet("link/complete", Name = "FinishGoogleLink")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> FinishLink(
        string? returnUrl,
        CancellationToken cancellationToken
    )
    {
        if (!providers.Google)
            return NotConfigured(linking: true);

        var accountId = User.AccountId();
        var info = await signIn.GetExternalLoginInfoAsync(accountId.ToString());
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null)
            return Refuse(
                Problems.ExternalSignInFailed,
                "There is no Google link to finish.",
                linking: true
            );

        var linked = await bus.InvokeAsync<Result>(
            new LinkExternalLogin(accountId, GoogleSignIn.Provider, info.ProviderKey),
            cancellationToken
        );
        return linked.IsSuccess ? LocalRedirect(Local(returnUrl)) : Refused(linked, linking: true);
    }

    private string Local(string? returnUrl) =>
        returnUrl is { Length: > 0 } && Url.IsLocalUrl(returnUrl) ? returnUrl : "/";

    private ActionResult NotConfigured(bool linking) =>
        Refuse(
            Problems.ExternalSignInNotConfigured,
            "Google sign-in is not set up on this server.",
            linking
        );

    // A browser navigation goes back into the app with the refusal's fixed name; anything else gets the problem.
    private ActionResult Refuse(Problem problem, string detail, bool linking) =>
        GoogleReturn.IsNavigation(Request)
            ? LocalRedirect(GoogleReturn.PathFor(problem, linking))
            : StatusCode(problem.Status, problem.Refusing(detail));

    private ActionResult Refused(ResultBase result, bool linking) =>
        result.Errors[0] switch
        {
            SignUpsClosed => Refuse(
                Problems.SignUpsClosed,
                "Ask someone on this server for an invitation.",
                linking
            ),
            InvitationNotUsable => Refuse(
                Problems.InvitationNotUsable,
                "That invitation cannot be used. It may have expired, been used or been withdrawn.",
                linking
            ),
            InvitationForAnotherEmail => Refuse(
                Problems.InvitationForAnotherEmail,
                "This invitation is for another email address.",
                linking
            ),
            ExternalEmailUnverified => Refuse(
                Problems.ExternalEmailUnverified,
                "Google has not verified that email address, so no account is made from it.",
                linking
            ),
            ExternalEmailInUse => Refuse(
                Problems.ExternalEmailInUse,
                "An account already uses the email of that Google account. Sign in the way you did before and link Google from your account.",
                linking
            ),
            ExternalLoginTaken => Refuse(
                Problems.ExternalLoginTaken,
                "That Google account is already linked to another account.",
                linking
            ),
            EmailInvalid or ExternalLoginIncomplete => Refuse(
                Problems.ExternalSignInFailed,
                "Google did not give an email address or an identity to sign in with.",
                linking
            ),
            NoSuchAccount => Unauthorized(),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
