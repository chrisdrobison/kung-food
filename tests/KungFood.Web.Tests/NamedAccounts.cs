using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

// Every account id is an account with this display name; nothing else of an account is kept.
internal sealed class NamedAccounts(string displayName) : IAccountRepository
{
    public Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Account?>(new Account(id, "sam@example.com", displayName));

    public Task<bool> EmailInUseAsync(
        string email,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RegisterAsync(
        Account account,
        Passkey passkey,
        Household household,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RegisterAsync(
        Account account,
        ExternalLogin login,
        Household household,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<Account?> FindByPasskeyAsync(
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<IReadOnlyList<Passkey>> PasskeysAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<Passkey?> FindPasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RecordPasskeyUseAsync(
        Guid accountId,
        Passkey passkey,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RemovePasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<Account?> FindByExternalLoginAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<IReadOnlyList<ExternalLogin>> ExternalLoginsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> AddExternalLoginAsync(
        Guid accountId,
        ExternalLogin login,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}
