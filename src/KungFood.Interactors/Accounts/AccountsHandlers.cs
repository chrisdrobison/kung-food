using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Invitations;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;

namespace KungFood.Interactors.Accounts;

[WolverineHandler]
public static class AccountsHandlers
{
    public static async Task<Result<Account>> Handle(
        StartRegistration command,
        IAccountRepository accounts,
        IServerSettingsRepository settings,
        IInvitationRepository invitations,
        ISignUpInviteRepository signUpInvites,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        var displayName = AccountRules.CleanDisplayName(command.DisplayName);

        if (FindRegistrationRefusal(email, displayName) is { } refusal)
            return Result.Fail<Account>(refusal);

        var (signUpRefusal, _) = await FindSignUpRefusalAsync(
            command.InvitationToken,
            email,
            settings,
            invitations,
            signUpInvites,
            time,
            cancellationToken
        );
        if (signUpRefusal is not null)
            return Result.Fail<Account>(signUpRefusal);

        if (await accounts.IsEmailInUseAsync(email, cancellationToken))
            return Result.Fail<Account>(new EmailTaken());

        return Result.Ok(new Account(Guid.CreateVersion7(), email, displayName));
    }

    public static async Task<Result> Handle(
        RegisterAccount command,
        IAccountRepository accounts,
        IServerSettingsRepository settings,
        IInvitationRepository invitations,
        ISignUpInviteRepository signUpInvites,
        FirstAdminRule firstAdmin,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        var displayName = AccountRules.CleanDisplayName(command.DisplayName);

        if (FindRegistrationRefusal(email, displayName) is { } refusal)
            return Result.Fail(refusal);

        var (signUpRefusal, bySignUpInvite) = await FindSignUpRefusalAsync(
            command.InvitationToken,
            email,
            settings,
            invitations,
            signUpInvites,
            time,
            cancellationToken
        );
        if (signUpRefusal is not null)
            return Result.Fail(signUpRefusal);

        var account = new Account(command.Id, email, displayName);

        return ToRegistrationResult(
            await accounts.RegisterAsync(
                account,
                command.Passkey,
                ChooseFirstHousehold(
                    account,
                    command.InvitationToken,
                    bySignUpInvite,
                    time.GetUtcNow()
                ),
                time.GetUtcNow(),
                firstAdmin.Allows(email),
                cancellationToken
            )
        );
    }

    public static async Task<Result> Handle(
        RegisterAccountWithPassword command,
        IAccountRepository accounts,
        IServerSettingsRepository settings,
        IInvitationRepository invitations,
        ISignUpInviteRepository signUpInvites,
        FirstAdminRule firstAdmin,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        var displayName = AccountRules.CleanDisplayName(command.DisplayName);

        if (FindRegistrationRefusal(email, displayName) is { } refusal)
            return Result.Fail(refusal);

        var (signUpRefusal, bySignUpInvite) = await FindSignUpRefusalAsync(
            command.InvitationToken,
            email,
            settings,
            invitations,
            signUpInvites,
            time,
            cancellationToken
        );
        if (signUpRefusal is not null)
            return Result.Fail(signUpRefusal);

        var account = new Account(command.Id, email, displayName);
        var password = new StoredPassword(command.PasswordHash, time.GetUtcNow(), 0, null);

        return ToRegistrationResult(
            await accounts.RegisterAsync(
                account,
                password,
                ChooseFirstHousehold(
                    account,
                    command.InvitationToken,
                    bySignUpInvite,
                    time.GetUtcNow()
                ),
                time.GetUtcNow(),
                firstAdmin.Allows(email),
                cancellationToken
            )
        );
    }

    public static async Task<Result<PasswordToCheck>> Handle(
        FindPasswordHashByEmail query,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        await accounts.FindPasswordByEmailAsync(
            AccountRules.CleanEmail(query.Email),
            cancellationToken
        )
            is var (accountId, password)
            ? CreatePasswordToCheck(accountId, password, time)
            : Result.Fail<PasswordToCheck>(new NoPassword());

    public static async Task<Result<PasswordToCheck>> Handle(
        FindPasswordHashByAccount query,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        await accounts.FindPasswordAsync(query.AccountId, cancellationToken) is { } password
            ? CreatePasswordToCheck(query.AccountId, password, time)
            : Result.Fail<PasswordToCheck>(new NoPassword());

    public static async Task<Result> Handle(
        RecordPasswordAttempt command,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        if (
            await accounts.FindPasswordAsync(command.AccountId, cancellationToken) is not { } stored
        )
            return Result.Fail(new NoPassword());

        if (PasswordRules.IsLocked(stored.LockedUntil, now))
            return Result.Fail(new PasswordLocked());

        if (command.Correct)
            return await accounts.RecordRightPasswordAsync(
                command.AccountId,
                now,
                cancellationToken
            )
                ? Result.Ok()
                : Result.Fail(new PasswordLocked());

        var until = await accounts.RecordWrongPasswordAsync(
            command.AccountId,
            now,
            cancellationToken
        );
        return PasswordRules.IsLocked(until, now) ? Result.Fail(new PasswordLocked()) : Result.Ok();
    }

    public static async Task<Result> Handle(
        SetPasswordHash command,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        await accounts.SetPasswordAsync(
            command.AccountId,
            command.PasswordHash,
            time.GetUtcNow(),
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchAccount());

    public static async Task<Result> Handle(
        RequestPasswordReset command,
        IAccountRepository accounts,
        IPasswordResetRepository resets,
        IEmailSender mail,
        TimeProvider time,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        if (
            !AccountRules.IsEmail(email)
            || await accounts.FindByEmailAsync(email, cancellationToken) is not { } account
        )
            return Result.Ok();

        var now = time.GetUtcNow();
        var issued = PasswordResetRules.Issue(Guid.CreateVersion7(), account.Id, now);
        var kept = await resets.AddAsync(
            issued.Reset,
            PasswordResetRules.HashToken(issued.Token)!,
            now - PasswordResetRules.Window,
            PasswordResetRules.MaxRequests,
            cancellationToken
        );
        if (!kept)
            return Result.Ok();

        var link = PasswordResetRules.BuildResetLink(command.PageAddress, issued.Token);
        try
        {
            await mail.SendAsync(
                PasswordResetRules.BuildResetMail(account.Email, link),
                cancellationToken
            );
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Only the kind of failure: the exception's own text could carry what was being sent.
            logs.CreateLogger("KungFood.Interactors.Accounts.AccountsHandlers")
                .LogWarning(
                    "A password reset email to account {AccountId} was not sent: {Failure}",
                    account.Id,
                    e.GetType().Name
                );
        }

        return Result.Ok();
    }

    public static async Task<Result> Handle(
        ResetPassword command,
        IPasswordResetRepository resets,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        PasswordResetRules.HashToken(command.Token) is { } hash
        && await resets.ResetPasswordAsync(
            hash,
            command.PasswordHash,
            time.GetUtcNow(),
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new PasswordResetNotUsable());

    public static async Task<Result> Handle(
        RemovePassword command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        ToRemovalResult<NoPassword>(
            await accounts.RemovePasswordAsync(command.AccountId, cancellationToken)
        );

    public static async Task<Result<bool>> Handle(
        HasPassword query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(await accounts.FindPasswordAsync(query.AccountId, cancellationToken) is not null);

    public static async Task<Result> Handle(
        CheckSignIn query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        await accounts.GetStatusAsync(query.AccountId, cancellationToken) switch
        {
            AccountStatus.Enabled => Result.Ok(),
            AccountStatus.Disabled => Result.Fail(new AccountDisabled()),
            _ => Result.Fail(new NoSuchAccount()),
        };

    public static async Task<Result<Account>> Handle(
        GetAccount query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        await accounts.FindAsync(query.Id, cancellationToken) is { } account
            ? Result.Ok(account)
            : Result.Fail<Account>(new NoSuchAccount());

    public static async Task<Result<Account>> Handle(
        FindAccountByPasskey query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        await accounts.FindByPasskeyAsync(query.CredentialId, cancellationToken) is { } account
            ? Result.Ok(account)
            : Result.Fail<Account>(new NoSuchAccount());

    public static async Task<Result<IReadOnlyList<Passkey>>> Handle(
        ListPasskeys query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) => Result.Ok(await accounts.ListPasskeysAsync(query.AccountId, cancellationToken));

    public static async Task<Result<Passkey>> Handle(
        GetPasskey query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        await accounts.FindPasskeyAsync(query.AccountId, query.CredentialId, cancellationToken)
            is { } passkey
            ? Result.Ok(passkey)
            : Result.Fail<Passkey>(new NoSuchPasskey());

    public static async Task<Result> Handle(
        RecordPasskeyUse command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        await accounts.RecordPasskeyUseAsync(command.AccountId, command.Passkey, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchPasskey());

    public static async Task<Result> Handle(
        RemovePasskey command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        ToRemovalResult<NoSuchPasskey>(
            await accounts.RemovePasskeyAsync(
                command.AccountId,
                command.CredentialId,
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        UnlinkExternalLogin command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        ToRemovalResult<NoSuchExternalLogin>(
            await accounts.RemoveExternalLoginAsync(
                command.AccountId,
                command.Provider,
                command.Subject,
                cancellationToken
            )
        );

    public static async Task<Result<Account>> Handle(
        SignInWithExternalLogin command,
        IAccountRepository accounts,
        IServerSettingsRepository settings,
        IInvitationRepository invitations,
        ISignUpInviteRepository signUpInvites,
        FirstAdminRule firstAdmin,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        if (command.Provider.Length == 0 || command.Subject.Length == 0)
            return Result.Fail<Account>(new ExternalLoginIncomplete());

        if (
            await accounts.FindByExternalLoginAsync(
                command.Provider,
                command.Subject,
                cancellationToken
            ) is
            { } existing
        )
            return Result.Ok(existing);

        if (!command.EmailVerified)
            return Result.Fail<Account>(new ExternalLoginEmailUnverified());

        var email = AccountRules.CleanEmail(command.Email);
        if (!AccountRules.IsEmail(email))
            return Result.Fail<Account>(new EmailInvalid());

        if (await accounts.IsEmailInUseAsync(email, cancellationToken))
            return Result.Fail<Account>(new ExternalLoginEmailTaken());

        var (signUpRefusal, bySignUpInvite) = await FindSignUpRefusalAsync(
            command.InvitationToken,
            email,
            settings,
            invitations,
            signUpInvites,
            time,
            cancellationToken
        );
        if (signUpRefusal is not null)
            return Result.Fail<Account>(signUpRefusal);

        var account = new Account(
            Guid.CreateVersion7(),
            email,
            AccountRules.ChooseDisplayName(command.DisplayName, email)
        );
        var now = time.GetUtcNow();
        var login = new ExternalLogin(command.Provider, command.Subject, now);

        var registered = await accounts.RegisterAsync(
            account,
            login,
            ChooseFirstHousehold(
                account,
                command.InvitationToken,
                bySignUpInvite,
                time.GetUtcNow()
            ),
            now,
            firstAdmin.Allows(email),
            cancellationToken
        );
        if (registered == AccountRegistrationResult.Registered)
            return Result.Ok(account);

        if (registered == AccountRegistrationResult.InvitationNotUsable)
            return Result.Fail<Account>(new InvitationNotUsable());

        // The same person signed in twice at once: the other request won, so this one finds its account.
        return
            await accounts.FindByExternalLoginAsync(
                command.Provider,
                command.Subject,
                cancellationToken
            )
                is { } winner
            ? Result.Ok(winner)
            : Result.Fail<Account>(new ExternalLoginEmailTaken());
    }

    public static async Task<Result> Handle(
        LinkExternalLogin command,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        if (command.Provider.Length == 0 || command.Subject.Length == 0)
            return Result.Fail(new ExternalLoginIncomplete());

        if (await accounts.FindAsync(command.AccountId, cancellationToken) is null)
            return Result.Fail(new NoSuchAccount());

        if (
            await accounts.FindByExternalLoginAsync(
                command.Provider,
                command.Subject,
                cancellationToken
            ) is
            { } owner
        )
            return owner.Id == command.AccountId
                ? Result.Ok()
                : Result.Fail(new ExternalLoginTaken());

        var now = time.GetUtcNow();
        var login = new ExternalLogin(command.Provider, command.Subject, now);
        return await accounts.AddExternalLoginAsync(command.AccountId, login, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new ExternalLoginTaken());
    }

    public static async Task<Result<IReadOnlyList<ExternalLogin>>> Handle(
        ListExternalLogins query,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    ) => Result.Ok(await accounts.ListExternalLoginsAsync(query.AccountId, cancellationToken));

    public static async Task<Result> Handle(
        CheckSignUpInvite query,
        ISignUpInviteRepository signUpInvites,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        SignUpInviteRules.HashToken(query.Token) is { } hash
        && await signUpInvites.FindUsableAsync(hash, time.GetUtcNow(), cancellationToken)
            is not null
            ? Result.Ok()
            : Result.Fail(new InvitationNotUsable());

    private static Result<PasswordToCheck> CreatePasswordToCheck(
        Guid accountId,
        StoredPassword password,
        TimeProvider time
    ) =>
        PasswordRules.IsLocked(password.LockedUntil, time.GetUtcNow())
            ? Result.Fail<PasswordToCheck>(new PasswordLocked())
            : Result.Ok(new PasswordToCheck(accountId, password.Hash));

    private static Result ToRegistrationResult(AccountRegistrationResult registration) =>
        registration switch
        {
            AccountRegistrationResult.Registered => Result.Ok(),
            AccountRegistrationResult.EmailTaken => Result.Fail(new EmailTaken()),
            _ => Result.Fail(new InvitationNotUsable()),
        };

    /// <summary>Finds why a sign-up is refused, and whether a sign-up invite admits it.</summary>
    private static async Task<(Error? Refusal, bool BySignUpInvite)> FindSignUpRefusalAsync(
        string? invitationToken,
        string email,
        IServerSettingsRepository settings,
        IInvitationRepository invitations,
        ISignUpInviteRepository signUpInvites,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrEmpty(invitationToken))
            return (
                await settings.GetSignUpModeAsync(cancellationToken) == SignUpMode.InviteOnly
                    ? new SignUpsClosed()
                    : null,
                false
            );

        if (InvitationRules.HashToken(invitationToken) is not { } hash)
            return (new InvitationNotUsable(), false);

        var now = time.GetUtcNow();
        if (await invitations.IsUsableAsync(hash, now, cancellationToken))
            return (null, false);

        return await signUpInvites.FindUsableAsync(hash, now, cancellationToken) switch
        {
            null => (new InvitationNotUsable(), false),
            { } invite when !invite.Allows(email) => (new InvitationForAnotherEmail(), false),
            _ => (null, true),
        };
    }

    private static FirstHouseholdSource ChooseFirstHousehold(
        Account account,
        string? invitationToken,
        bool bySignUpInvite,
        DateTimeOffset now
    )
    {
        if (string.IsNullOrEmpty(invitationToken))
            return FirstHouseholdSource.Start(
                Household.CreateStartingHousehold(account, Guid.CreateVersion7(), now)
            );

        var hash = InvitationRules.HashToken(invitationToken)!;
        return bySignUpInvite
            ? FirstHouseholdSource.StartBySignUpInvite(
                Household.CreateStartingHousehold(account, Guid.CreateVersion7(), now),
                hash
            )
            : FirstHouseholdSource.JoinBy(hash);
    }

    private static Result ToRemovalResult<TMissing>(SignInMethodRemovalResult removal)
        where TMissing : Error, new() =>
        removal switch
        {
            SignInMethodRemovalResult.Removed => Result.Ok(),
            SignInMethodRemovalResult.NotFound => Result.Fail(new TMissing()),
            _ => Result.Fail(new LastSignInMethod()),
        };

    private static Error? FindRegistrationRefusal(string email, string displayName)
    {
        if (!AccountRules.IsEmail(email))
            return new EmailInvalid();
        if (displayName.Length == 0)
            return new DisplayNameMissing();
        if (displayName.Length > AccountRules.DisplayNameMaxLength)
            return new DisplayNameTooLong(AccountRules.DisplayNameMaxLength);
        return null;
    }
}
