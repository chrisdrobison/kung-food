using KungFood.Domain.Accounts;

namespace KungFood.Repositories;

/// <summary>Where accounts, their passkeys, their external logins and their passwords are kept.</summary>
public interface IAccountRepository
{
    /// <summary>Whether an account already uses this email, whatever its case.</summary>
    Task<bool> EmailInUseAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Keeps a new account, made at <paramref name="createdAt"/>, its first passkey and its first household together, and makes the account the first instance admin when <paramref name="mayBeFirstAdmin"/> and no admin exists. The household is one the account starts and owns (claiming a sign-up invite in the same transaction, when it came with one), or the one an invitation opens, which the account joins as a Member while the invitation is used, all in one transaction. Not <see cref="AccountRegistration.Registered"/>, with nothing kept, when the email is already in use, or when the invitation or sign-up invite is not usable.</summary>
    Task<AccountRegistration> RegisterAsync(
        Account account,
        Passkey passkey,
        FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps a new account, made at <paramref name="createdAt"/>, its first external login and its first household together, and makes the account the first instance admin when <paramref name="mayBeFirstAdmin"/> and no admin exists. The household is one the account starts and owns (claiming a sign-up invite in the same transaction, when it came with one), or the one an invitation opens, which the account joins as a Member while the invitation is used, all in one transaction. Not <see cref="AccountRegistration.Registered"/>, with nothing kept, when the email or the login is already in use, or when the invitation or sign-up invite is not usable.</summary>
    Task<AccountRegistration> RegisterAsync(
        Account account,
        ExternalLogin login,
        FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps a new account, made at <paramref name="createdAt"/>, its password and its first household together, and makes the account the first instance admin when <paramref name="mayBeFirstAdmin"/> and no admin exists. The household is one the account starts and owns (claiming a sign-up invite in the same transaction, when it came with one), or the one an invitation opens, which the account joins as a Member while the invitation is used, all in one transaction. Not <see cref="AccountRegistration.Registered"/>, with nothing kept, when the email is already in use, or when the invitation or sign-up invite is not usable.</summary>
    Task<AccountRegistration> RegisterAsync(
        Account account,
        StoredPassword password,
        FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    );

    /// <summary>Sets the account's last sign-in to <paramref name="at"/>. Nothing happens when there is no such account.</summary>
    Task RecordSignInAsync(
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether the account may sign in: it does not exist, is enabled, or an admin has disabled it. One read by primary key.</summary>
    Task<AccountStatus> StatusAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>The account with this id, or null when there is none.</summary>
    Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The account that uses this email, whatever its case, or null when none does.</summary>
    Task<Account?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>The account that owns the passkey with this credential id, or null when none does.</summary>
    Task<Account?> FindByPasskeyAsync(
        byte[] credentialId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every passkey of the account, oldest first.</summary>
    Task<IReadOnlyList<Passkey>> PasskeysAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>One passkey of the account, or null when it has none with this credential id.</summary>
    Task<Passkey?> FindPasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps the sign count, flags and name of a passkey the account already has. False when it has no such passkey.</summary>
    Task<bool> RecordPasskeyUseAsync(
        Guid accountId,
        Passkey passkey,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the passkey, unless it is the account's only way to sign in.</summary>
    Task<SignInMethodRemoval> RemovePasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The account that owns the login with this provider and subject, or null when none does.</summary>
    Task<Account?> FindByExternalLoginAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every external login of the account, oldest first.</summary>
    Task<IReadOnlyList<ExternalLogin>> ExternalLoginsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Gives the account the login. False when some account already has a login with this provider and subject.</summary>
    Task<bool> AddExternalLoginAsync(
        Guid accountId,
        ExternalLogin login,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the login, unless it is the account's only way to sign in. The check and the removal cannot interleave with another removal for the same account.</summary>
    Task<SignInMethodRemoval> RemoveExternalLoginAsync(
        Guid accountId,
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    );

    /// <summary>The account's password, or null when it has none.</summary>
    Task<StoredPassword?> PasswordAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The password of the account that uses this email, with the account's id, or null when no account has both.</summary>
    Task<(Guid AccountId, StoredPassword Password)?> PasswordByEmailAsync(
        string email,
        CancellationToken cancellationToken = default
    );

    /// <summary>Gives the account this password, replacing any it had and clearing the wrong-password count. False when the account does not exist.</summary>
    Task<bool> SetPasswordAsync(
        Guid accountId,
        string hash,
        DateTimeOffset setAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>Adds one wrong password to the count and sets the lock when the count reaches the limit, in one statement, so attempts at the same moment are all counted. Returns the lock's end.</summary>
    Task<DateTimeOffset?> RecordWrongPasswordAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Clears the wrong-password count unless the account is locked at <paramref name="now"/>. False when it is locked or has no password.</summary>
    Task<bool> RecordRightPasswordAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the password, unless it is the account's only way to sign in. Takes the same lock as the other removals.</summary>
    Task<SignInMethodRemoval> RemovePasswordAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );
}
