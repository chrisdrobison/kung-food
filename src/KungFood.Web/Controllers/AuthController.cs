using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Web.Auth;
using KungFood.Web.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Registers an account with a passkey or a password, signs it in and out, sets, removes or resets its password, and says who is signed in.</summary>
[ApiController]
[Route("/api/auth")]
public sealed class AuthController(
    IMessageBus bus,
    SignInManager<SessionAccount> signIn,
    SignInAvailability providers,
    PasswordHashing passwords,
    IConfiguration configuration,
    ILogger<AuthController> logger
) : ControllerBase
{
    private const string Json = "application/json";
    private const string InvitationHeader = "X-KF-Invitation";

    /// <summary>Checks a would-be account and returns the WebAuthn options for creating its passkey.</summary>
    /// <param name="request">The email and display name to register.</param>
    /// <response code="200">The WebAuthn credential creation options, a JSON object for the browser to pass to <c>navigator.credentials.create</c>.</response>
    /// <response code="400">The email or display name is not usable, or the request header is missing.</response>
    /// <response code="403">The server is invite only and no invitation was sent, or the invitation is a sign-up invite for another email address (<c>invitation-for-another-email</c>).</response>
    /// <response code="404">The invitation is unknown, expired, already used or revoked. The four are the same response.</response>
    /// <response code="409">An account already uses that email.</response>
    [HttpPost("register/begin", Name = "BeginRegistration")]
    [AllowAnonymous]
    [ProducesResponseType<JsonElement>(StatusCodes.Status200OK, Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<JsonElement>> BeginRegistration(
        PasskeyRegistration request,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Account>>(
            new StartRegistration(
                request.Email ?? "",
                request.DisplayName ?? "",
                request.Invitation
            ),
            cancellationToken
        );
        if (started.IsFailed)
            return ToRefusal(started);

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

    /// <summary>Verifies the new passkey, creates the account and signs it in. With an invitation the account joins that household and the invitation is used.</summary>
    /// <param name="credential">The credential as the browser serialised it, from <c>PublicKeyCredential.toJSON()</c>.</param>
    /// <param name="invitation">The token of the household invitation sent when the registration began, if any. A header, so it is in no address.</param>
    /// <response code="200">The account, now signed in.</response>
    /// <response code="400">The passkey was not accepted, the account's details no longer pass, or the request header is missing.</response>
    /// <response code="403">The server became invite only since the registration began and no invitation was sent, or the invitation is a sign-up invite for another email address (<c>invitation-for-another-email</c>).</response>
    /// <response code="404">The invitation is unknown, expired, already used or revoked. The four are the same response.</response>
    /// <response code="409">An account has taken that email since the registration began.</response>
    [HttpPost("register/finish", Name = "FinishRegistration")]
    [AllowAnonymous]
    [Consumes(Json)]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> FinishRegistration(
        [FromBody] JsonElement credential,
        [FromHeader(Name = InvitationHeader)] string? invitation,
        CancellationToken cancellationToken
    )
    {
        var json = credential.GetRawText();
        var attestation = await RunPasskeyCeremonyAsync(() =>
            signIn.PerformPasskeyAttestationAsync(json)
        );
        if (
            attestation is not { Succeeded: true }
            || !Guid.TryParse(attestation.UserEntity.Id, out var id)
        )
        {
            logger.LogWarning(
                "Passkey registration rejected: {Reason}",
                attestation?.Failure?.Message ?? "no registration was in progress"
            );
            return RefusePasskey();
        }

        var registered = await bus.InvokeAsync<Result>(
            new RegisterAccount(
                id,
                attestation.UserEntity.Name,
                attestation.UserEntity.DisplayName,
                attestation.Passkey.ToDomain(),
                invitation
            ),
            cancellationToken
        );
        if (registered.IsFailed)
            return ToRefusal(registered);

        var created = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        if (created.IsFailed)
            return ToRefusal(created);

        await signIn.SignInAsync(created.Value.ToSession(), isPersistent: true);
        return Ok(await SummariseAccountAsync(created.Value, cancellationToken));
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
    /// <response code="403">An admin has disabled the account.</response>
    [HttpPost("sign-in/finish", Name = "FinishSignIn")]
    [AllowAnonymous]
    [Consumes(Json)]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> FinishSignIn(
        [FromBody] JsonElement credential,
        CancellationToken cancellationToken
    )
    {
        var json = credential.GetRawText();
        var result = await RunPasskeyCeremonyAsync(() => signIn.PasskeySignInAsync(json));
        if (result is { IsNotAllowed: true })
            return RefuseDisabledAccount();
        if (result is not { Succeeded: true } || User.FindAccountId() is not { } id)
            return Refuse(Problems.SignInFailed, "That passkey did not sign you in.");

        var read = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        return read.IsSuccess
            ? Ok(await SummariseAccountAsync(read.Value, cancellationToken))
            : Refuse(Problems.SignInFailed, "That passkey did not sign you in.");
    }

    /// <summary>Creates an account with an email and a password and signs it in. It starts a household it owns, or with an invitation joins that household.</summary>
    /// <param name="request">The email, display name and password, and the invitation if there is one.</param>
    /// <response code="200">The account, now signed in.</response>
    /// <response code="400">The email, display name or password is not usable, or the request header is missing.</response>
    /// <response code="403">The server is invite only and no invitation was sent, or the invitation is a sign-up invite for another email address (<c>invitation-for-another-email</c>).</response>
    /// <response code="404">The invitation is unknown, expired, already used or revoked. The four are the same response.</response>
    /// <response code="409">An account already uses that email.</response>
    [HttpPost("register/password", Name = "RegisterWithPassword")]
    [AllowAnonymous]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<AccountSummary>> RegisterWithPassword(
        PasswordRegistration request,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Account>>(
            new StartRegistration(
                request.Email ?? "",
                request.DisplayName ?? "",
                request.Invitation
            ),
            cancellationToken
        );
        if (started.IsFailed)
            return ToRefusal(started);

        if (!PasswordRules.IsAcceptable(request.Password ?? ""))
            return RefuseInvalidPassword();

        var account = started.Value;
        var registered = await bus.InvokeAsync<Result>(
            new RegisterAccountWithPassword(
                account.Id,
                account.Email,
                account.DisplayName,
                passwords.Hash(request.Password!),
                request.Invitation
            ),
            cancellationToken
        );
        if (registered.IsFailed)
            return ToRefusal(registered);

        await signIn.SignInAsync(account.ToSession(), isPersistent: true);
        return Ok(await SummariseAccountAsync(account, cancellationToken));
    }

    /// <summary>Signs in with an email and a password. An unknown email, an account with no password and a wrong password are the same 401.</summary>
    /// <param name="request">The email and password.</param>
    /// <response code="200">The account, now signed in.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">The email and password did not sign anyone in.</response>
    /// <response code="403">The password is right and an admin has disabled the account.</response>
    /// <response code="429">Password sign-in is locked after 5 wrong passwords in a row.</response>
    [HttpPost("sign-in/password", Name = "SignInWithPassword")]
    [AllowAnonymous]
    [ProducesResponseType<AccountSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    public async Task<ActionResult<AccountSummary>> SignInWithPassword(
        PasswordCredentials request,
        CancellationToken cancellationToken
    )
    {
        var password = request.Password ?? "";
        var found = await bus.InvokeAsync<Result<PasswordToCheck>>(
            new FindPasswordHashByEmail(request.Email ?? ""),
            cancellationToken
        );
        if (found.IsFailed)
        {
            if (found.HasError<PasswordLocked>())
                return ToRefusal(found);

            passwords.SpendVerificationTime(password);
            return RefuseSignIn();
        }

        var id = found.Value.AccountId;
        var matches = passwords.Matches(found.Value.Hash, password);
        var recorded = await bus.InvokeAsync<Result>(
            new RecordPasswordAttempt(id, matches),
            cancellationToken
        );
        if (recorded.IsFailed)
            return ToRefusal(recorded);
        if (!matches)
            return RefuseSignIn();

        var read = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        if (read.IsFailed)
            return RefuseSignIn();

        var session = read.Value.ToSession();
        if (!await signIn.CanSignInAsync(session))
            return RefuseDisabledAccount();

        await signIn.SignInAsync(session, isPersistent: true);
        return Ok(await SummariseAccountAsync(read.Value, cancellationToken));
    }

    /// <summary>Emails the account that uses an address a link to set a new password. It answers 202 whether or not an account does, so it does not say who has one.</summary>
    /// <param name="request">The email address.</param>
    /// <response code="202">Accepted. Mail is on its way if an account uses the address and has not asked too often.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="404">This server sends no email.</response>
    [HttpPost("password/reset/request", Name = "RequestPasswordReset")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> RequestPasswordReset(
        PasswordResetRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!providers.PasswordReset)
            return Refuse(Problems.EmailNotConfigured, "This server does not send email.");

        await bus.InvokeAsync<Result>(
            new RequestPasswordReset(
                request.Email ?? "",
                $"{PublicOrigin.From(configuration)}/reset-password"
            ),
            cancellationToken
        );
        return Accepted();
    }

    /// <summary>Sets a new password with the token of an emailed link, and spends the link. It does not sign anyone in.</summary>
    /// <param name="request">The token and the new password.</param>
    /// <response code="204">The password is set, and any lock on the account is cleared.</response>
    /// <response code="400">The new password is not usable, which leaves the link unspent, or the request header is missing.</response>
    /// <response code="404">The link is unknown, expired, used or replaced.</response>
    [HttpPost("password/reset", Name = "ResetPassword")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> ResetPassword(
        PasswordResetCompletion request,
        CancellationToken cancellationToken
    )
    {
        if (!PasswordRules.IsAcceptable(request.NewPassword ?? ""))
            return RefuseInvalidPassword();

        var reset = await bus.InvokeAsync<Result>(
            new ResetPassword(request.Token ?? "", passwords.Hash(request.NewPassword!)),
            cancellationToken
        );
        return reset.IsSuccess ? NoContent() : ToRefusal(reset);
    }

    /// <summary>Sets the signed-in account's password, or changes it. An account that has one must send the current one.</summary>
    /// <param name="request">The current password, when there is one, and the new one.</param>
    /// <response code="204">The password is set.</response>
    /// <response code="400">The new password is not usable, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The current password is wrong. It counts toward the lock.</response>
    /// <response code="429">Password sign-in is locked after 5 wrong passwords in a row.</response>
    [HttpPut("password", Name = "SetPassword")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    public async Task<ActionResult> SetPassword(
        PasswordChange request,
        CancellationToken cancellationToken
    )
    {
        if (!PasswordRules.IsAcceptable(request.NewPassword ?? ""))
            return RefuseInvalidPassword();

        var id = User.GetAccountId();
        var current = await bus.InvokeAsync<Result<PasswordToCheck>>(
            new FindPasswordHashByAccount(id),
            cancellationToken
        );
        if (current.HasError<PasswordLocked>())
            return ToRefusal(current);

        if (current.IsSuccess)
        {
            var matches = passwords.Matches(current.Value.Hash, request.CurrentPassword ?? "");
            var recorded = await bus.InvokeAsync<Result>(
                new RecordPasswordAttempt(id, matches),
                cancellationToken
            );
            if (recorded.IsFailed)
                return ToRefusal(recorded);
            if (!matches)
                return Refuse(Problems.CurrentPasswordWrong, "That is not the current password.");
        }

        var set = await bus.InvokeAsync<Result>(
            new SetPasswordHash(id, passwords.Hash(request.NewPassword!)),
            cancellationToken
        );
        return set.IsSuccess ? NoContent() : ToRefusal(set);
    }

    /// <summary>Removes the signed-in account's password. An account keeps at least one way to sign in.</summary>
    /// <response code="204">The password is removed.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The account has no password.</response>
    /// <response code="409">It is the account's only way to sign in.</response>
    [HttpDelete("password", Name = "RemovePassword")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> RemovePassword(CancellationToken cancellationToken)
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemovePassword(User.GetAccountId()),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed);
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

    /// <summary>Names the households that deleting the signed-in account would delete too, because it is their only member.</summary>
    /// <response code="200">The households' names, in order; none when no household would be deleted.</response>
    /// <response code="401">Nobody is signed in, or the account no longer exists.</response>
    [HttpGet("account/deletion", Name = "GetOwnAccountDeletionPreview")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<AccountDeletionPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<AccountDeletionPreview>> PreviewOwnDeletion(
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<Domain.Admin.AccountDeletionPreview>>(
            new GetAccountDeletionPreview(User.GetAccountId()),
            cancellationToken
        );
        return result.IsSuccess
            ? Ok(new AccountDeletionPreview(result.Value.HouseholdNames))
            : ToRefusal(result);
    }

    /// <summary>Deletes the signed-in account: its sign-ins, access tokens, OAuth connections and sessions go, and each household it is the only member of is suspended and deleted. What it made in other households stays. It cannot be undone. Needs a sign-in of the last 5 minutes. The session is signed out.</summary>
    /// <param name="request">The account's email, to confirm.</param>
    /// <response code="204">The account is deleted and the session signed out.</response>
    /// <response code="400">The email is not the account's email, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in, or the account no longer exists.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time: sign in again and repeat.</response>
    /// <response code="409">The account is the only enabled instance admin.</response>
    [HttpPost("account/deletion", Name = "DeleteOwnAccount")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> DeleteOwnAccount(
        AccountDeletionRequest request,
        CancellationToken cancellationToken
    )
    {
        var id = User.GetAccountId();
        var result = await bus.InvokeAsync<Result>(
            new DeleteAccount(id, id, request.Email, await HttpContext.ReadSignedInAtAsync()),
            cancellationToken
        );
        if (result.IsFailed)
            return ToRefusal(result);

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
    public async Task<ActionResult<AccountSummary>> GetSignedInAccount(
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Account>>(
            new GetAccount(User.GetAccountId()),
            cancellationToken
        );
        return read.IsSuccess
            ? Ok(await SummariseAccountAsync(read.Value, cancellationToken))
            : ToRefusal(read);
    }

    /// <summary>Says which outside sign-in providers this server is set up for, so a sign-in page knows which buttons to show.</summary>
    /// <response code="200">The providers.</response>
    [HttpGet("providers", Name = "GetExternalProviders")]
    [AllowAnonymous]
    [ProducesResponseType<SignInAvailability>(StatusCodes.Status200OK)]
    public ActionResult<SignInAvailability> ListProviders() => Ok(providers);

    /// <summary>Says whether this server is invite only, so a sign-up screen knows whether to show its form.</summary>
    /// <response code="200">Whether only a person with an invitation can create an account.</response>
    [HttpGet("sign-ups", Name = "GetSignUpStatus")]
    [AllowAnonymous]
    [ProducesResponseType<SignUpStatus>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SignUpStatus>> GetSignUpStatus(
        CancellationToken cancellationToken
    ) =>
        Ok(
            new SignUpStatus(
                (
                    await bus.InvokeAsync<Result<Domain.Admin.SignUpMode>>(
                        new GetSignUpMode(),
                        cancellationToken
                    )
                ).Value == Domain.Admin.SignUpMode.InviteOnly
            )
        );

    /// <summary>Says whether a sign-up invite's token can still be used, so the sign-up screen knows whether to show its form. It does not say which email the invite is bound to.</summary>
    /// <param name="request">The token from the invite's link.</param>
    /// <response code="204">The invite can be used.</response>
    /// <response code="404">The invite is unknown, expired, already used or revoked. The four are the same response.</response>
    [HttpPost("sign-up-invites/check", Name = "CheckSignUpInvite")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> CheckSignUpInvite(
        SignUpInviteCheck request,
        CancellationToken cancellationToken
    )
    {
        var checkedInvite = await bus.InvokeAsync<Result>(
            new CheckSignUpInvite(request.Token),
            cancellationToken
        );
        return checkedInvite.IsSuccess ? NoContent() : ToRefusal(checkedInvite);
    }

    /// <summary>Lists the ways the signed-in account can sign in.</summary>
    /// <response code="200">The passkey count, the linked outside logins and whether there is a password.</response>
    /// <response code="401">Nobody is signed in, or the account no longer exists.</response>
    [HttpGet("sign-in-methods", Name = "GetSignInMethods")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<SignInMethods>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<SignInMethods>> ListSignInMethods(
        CancellationToken cancellationToken
    )
    {
        var id = User.GetAccountId();
        var account = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        if (account.IsFailed)
            return ToRefusal(account);

        var passkeys = await bus.InvokeAsync<Result<IReadOnlyList<Passkey>>>(
            new ListPasskeys(id),
            cancellationToken
        );
        var logins = await bus.InvokeAsync<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(id),
            cancellationToken
        );
        var password = await bus.InvokeAsync<Result<bool>>(new HasPassword(id), cancellationToken);
        return Ok(
            new SignInMethods(
                passkeys.Value.Count,
                [
                    .. logins.Value.Select(l => new ExternalLoginSummary(
                        l.Provider,
                        l.Subject,
                        l.LinkedAt
                    )),
                ],
                password.Value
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
            new UnlinkExternalLogin(User.GetAccountId(), provider, subject),
            cancellationToken
        );
        return unlinked.IsSuccess ? NoContent() : ToRefusal(unlinked);
    }

    private async Task<AccountSummary> SummariseAccountAsync(
        Account account,
        CancellationToken cancellationToken
    )
    {
        var admin = await bus.InvokeAsync<Result<bool>>(
            new IsInstanceAdmin(account.Id),
            cancellationToken
        );
        return new(account.Id, account.Email, account.DisplayName, admin.IsSuccess && admin.Value);
    }

    /// <summary>Runs a passkey ceremony, returning null when its state cookie is absent.</summary>
    private async Task<T?> RunPasskeyCeremonyAsync<T>(Func<Task<T>> perform)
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
        StatusCode(problem.Status, problem.CreateProblemDetails(detail));

    private ObjectResult RefuseInvalidPassword() =>
        Refuse(
            Problems.PasswordInvalid,
            $"A password has {PasswordRules.MinLength} to {PasswordRules.MaxLength} characters."
        );

    private ObjectResult RefuseSignIn() =>
        Refuse(Problems.SignInFailed, "That email and password did not sign you in.");

    private ObjectResult RefuseDisabledAccount() =>
        Refuse(Problems.AccountDisabled, Problems.AccountDisabled.Title);

    private ObjectResult RefusePasskey() =>
        Refuse(Problems.PasskeyRejected, "That passkey could not be verified. Try again.");

    private ActionResult ToRefusal(ResultBase result) =>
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
            SignUpsClosed => Refuse(
                Problems.SignUpsClosed,
                "Ask someone on this server for an invitation."
            ),
            InvitationNotUsable => Refuse(
                Problems.InvitationNotUsable,
                "That invitation cannot be used. It may have expired, been used or been withdrawn."
            ),
            InvitationForAnotherEmail => Refuse(
                Problems.InvitationForAnotherEmail,
                "This invitation is for another email address."
            ),
            NoSuchExternalLogin => Refuse(
                Problems.NoSuchExternalLogin,
                "This account has no such sign-in."
            ),
            LastSignInMethod => Refuse(
                Problems.LastSignInMethod,
                "This is the only way to sign in, so it cannot be removed."
            ),
            NoPassword => Refuse(Problems.NoPassword, "This account has no password."),
            PasswordResetNotUsable => Refuse(
                Problems.PasswordResetNotUsable,
                "That link no longer works. Ask for a new one."
            ),
            PasswordLocked => Refuse(
                Problems.PasswordLocked,
                "Too many wrong passwords. Try again in 15 minutes, or sign in another way."
            ),
            RecentSignInRequired => Refuse(Problems.SignInAgain, "Sign in again to continue."),
            AccountEmailMismatch => Refuse(
                Problems.AccountEmailMismatch,
                "That is not the account's email."
            ),
            LastAdmin => Refuse(Problems.LastAdmin, "The server needs at least one admin."),
            NoSuchAccount => Unauthorized(),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
