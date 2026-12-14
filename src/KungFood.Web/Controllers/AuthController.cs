using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Registers an account with a passkey, signs it in and out, and says who is signed in.</summary>
[ApiController]
[Route("/api/auth")]
public sealed class AuthController(
    IMessageBus bus,
    SignInManager<SessionAccount> signIn,
    ExternalProviders providers,
    ILogger<AuthController> logger
) : ControllerBase
{
    private const string Json = "application/json";

    /// <summary>Checks a would-be account and returns the WebAuthn options for creating its passkey.</summary>
    /// <param name="request">The email and display name to register.</param>
    /// <response code="200">The WebAuthn credential creation options, a JSON object for the browser to pass to <c>navigator.credentials.create</c>.</response>
    /// <response code="400">The email or display name is not usable, or the request header is missing.</response>
    /// <response code="409">An account already uses that email.</response>
    [HttpPost("register/begin", Name = "BeginRegistration")]
    [AllowAnonymous]
    [ProducesResponseType<JsonElement>(StatusCodes.Status200OK, Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<JsonElement>> BeginRegistration(
        NewAccount request,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Account>>(
            new StartRegistration(request.Email ?? "", request.DisplayName ?? ""),
            cancellationToken
        );
        if (started.IsFailed)
            return Refused(started);

        var account = started.Value;
        var options = await signIn.MakePasskeyCreationOptionsAsync(
            new PasskeyUserEntity
            {
                Id = account.Id.ToString(),
                Name = account.Email,
                DisplayName = account.DisplayName,
            }
        );
        return Content(options, Json);
    }

    /// <summary>Verifies the new passkey, creates the account and signs it in.</summary>
    /// <param name="credential">The credential as the browser serialised it, from <c>PublicKeyCredential.toJSON()</c>.</param>
    /// <response code="200">The account, now signed in.</response>
    /// <response code="400">The passkey was not accepted, the account's details no longer pass, or the request header is missing.</response>
    /// <response code="409">An account has taken that email since the registration began.</response>
    [HttpPost("register/finish", Name = "FinishRegistration")]
    [AllowAnonymous]
    [Consumes(Json)]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> FinishRegistration(
        [FromBody] JsonElement credential,
        CancellationToken cancellationToken
    )
    {
        var json = credential.GetRawText();
        var attestation = await Ceremony(() => signIn.PerformPasskeyAttestationAsync(json));
        if (
            attestation is not { Succeeded: true }
            || !Guid.TryParse(attestation.UserEntity.Id, out var id)
        )
        {
            logger.LogWarning(
                "Passkey registration rejected: {Reason}",
                attestation?.Failure?.Message ?? "no registration was in progress"
            );
            return PasskeyRejected();
        }

        var registered = await bus.InvokeAsync<Result>(
            new RegisterAccount(
                id,
                attestation.UserEntity.Name,
                attestation.UserEntity.DisplayName,
                attestation.Passkey.ToDomain()
            ),
            cancellationToken
        );
        if (registered.IsFailed)
            return Refused(registered);

        var created = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        if (created.IsFailed)
            return Refused(created);

        await signIn.SignInAsync(created.Value.ToSession(), isPersistent: true);
        return Ok(Summarise(created.Value));
    }

    /// <summary>Returns the WebAuthn options for signing in with any passkey on this site.</summary>
    /// <response code="200">The WebAuthn credential request options, a JSON object for the browser to pass to <c>navigator.credentials.get</c>.</response>
    /// <response code="400">The request header is missing.</response>
    [HttpPost("sign-in/begin", Name = "BeginSignIn")]
    [AllowAnonymous]
    [ProducesResponseType<JsonElement>(StatusCodes.Status200OK, Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    public async Task<ActionResult<JsonElement>> BeginSignIn() =>
        Content(await signIn.MakePasskeyRequestOptionsAsync(null), Json);

    /// <summary>Verifies the passkey assertion and signs its account in.</summary>
    /// <param name="credential">The credential as the browser serialised it, from <c>PublicKeyCredential.toJSON()</c>.</param>
    /// <response code="200">The account, now signed in.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">The passkey was not accepted.</response>
    [HttpPost("sign-in/finish", Name = "FinishSignIn")]
    [AllowAnonymous]
    [Consumes(Json)]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> FinishSignIn(
        [FromBody] JsonElement credential,
        CancellationToken cancellationToken
    )
    {
        var json = credential.GetRawText();
        var result = await Ceremony(() => signIn.PasskeySignInAsync(json));
        if (result is not { Succeeded: true } || User.FindAccountId() is not { } id)
            return Refuse(Problems.SignInFailed, "That passkey did not sign you in.");

        var read = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        return read.IsSuccess
            ? Ok(Summarise(read.Value))
            : Refuse(Problems.SignInFailed, "That passkey did not sign you in.");
    }

    /// <summary>Ends the session.</summary>
    /// <response code="204">Signed out.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpPost("sign-out", Name = "SignOut")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult> SignOutAccount()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Says who is signed in.</summary>
    /// <response code="200">The signed-in account.</response>
    /// <response code="401">Nobody is signed in, or the account no longer exists.</response>
    [HttpGet("me", Name = "GetSignedInAccount")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> Me(CancellationToken cancellationToken)
    {
        var read = await bus.InvokeAsync<Result<Account>>(
            new GetAccount(User.AccountId()),
            cancellationToken
        );
        return read.IsSuccess ? Ok(Summarise(read.Value)) : Refused(read);
    }

    /// <summary>Says which outside sign-in providers this server is set up for, so a sign-in page knows which buttons to show.</summary>
    /// <response code="200">The providers.</response>
    [HttpGet("providers", Name = "GetExternalProviders")]
    [AllowAnonymous]
    [ProducesResponseType<ExternalProviders>(StatusCodes.Status200OK)]
    public ActionResult<ExternalProviders> Providers() => Ok(providers);

    /// <summary>Lists the ways the signed-in account can sign in.</summary>
    /// <response code="200">The passkey count and the linked outside logins.</response>
    /// <response code="401">Nobody is signed in, or the account no longer exists.</response>
    [HttpGet("sign-in-methods", Name = "GetSignInMethods")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<SignInMethods>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<SignInMethods>> Methods(CancellationToken cancellationToken)
    {
        var id = User.AccountId();
        var account = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        if (account.IsFailed)
            return Refused(account);

        var passkeys = await bus.InvokeAsync<Result<IReadOnlyList<Passkey>>>(
            new ListPasskeys(id),
            cancellationToken
        );
        var logins = await bus.InvokeAsync<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(id),
            cancellationToken
        );
        return Ok(
            new SignInMethods(
                passkeys.Value.Count,
                [
                    .. logins.Value.Select(l => new ExternalLoginSummary(
                        l.Provider,
                        l.Subject,
                        l.LinkedAt
                    )),
                ]
            )
        );
    }

    /// <summary>Removes a linked outside login from the signed-in account. An account keeps at least one way to sign in.</summary>
    /// <param name="provider">The provider's name, for example <c>google</c>.</param>
    /// <param name="subject">The provider's identifier for the person, as listed by the sign-in methods.</param>
    /// <response code="204">The login is removed.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The account has no such login.</response>
    /// <response code="409">It is the account's only way to sign in.</response>
    [HttpDelete("external-logins/{provider}/{subject}", Name = "UnlinkExternalLogin")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> Unlink(
        string provider,
        string subject,
        CancellationToken cancellationToken
    )
    {
        var unlinked = await bus.InvokeAsync<Result>(
            new UnlinkExternalLogin(User.AccountId(), provider, subject),
            cancellationToken
        );
        return unlinked.IsSuccess ? NoContent() : Refused(unlinked);
    }

    private static AccountSummary Summarise(Account account) =>
        new(account.Id, account.Email, account.DisplayName);

    // Identity throws when the ceremony's state cookie is absent; to the caller that is a refused credential.
    private async Task<T?> Ceremony<T>(Func<Task<T>> perform)
        where T : class
    {
        try
        {
            return await perform();
        }
        catch (InvalidOperationException e)
        {
            logger.LogWarning(e, "Passkey ceremony failed");
            return null;
        }
    }

    private ObjectResult Refuse(Problem problem, string detail) =>
        StatusCode(problem.Status, problem.Refusing(detail));

    private ObjectResult PasskeyRejected() =>
        Refuse(Problems.PasskeyRejected, "That passkey could not be verified. Try again.");

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            EmailInvalid => Refuse(
                Problems.EmailInvalid,
                "Enter an email address such as name@example.com."
            ),
            DisplayNameMissing => Refuse(Problems.DisplayNameMissing, "Enter a name to show."),
            DisplayNameTooLong tooLong => Refuse(
                Problems.DisplayNameTooLong,
                $"A display name can be at most {tooLong.Limit} characters."
            ),
            EmailTaken => Refuse(Problems.EmailTaken, "An account already uses that email."),
            NoSuchExternalLogin => Refuse(
                Problems.NoSuchExternalLogin,
                "This account has no such sign-in."
            ),
            LastSignInMethod => Refuse(
                Problems.LastSignInMethod,
                "This is the only way to sign in, so it cannot be removed."
            ),
            NoSuchAccount => Unauthorized(),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
