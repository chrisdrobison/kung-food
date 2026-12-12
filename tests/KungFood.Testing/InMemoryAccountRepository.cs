using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Testing;

public sealed class InMemoryAccountRepository(InMemoryHouseholdRepository households)
    : IAccountRepository
{
    private readonly List<Account> _accounts = [];
    private readonly List<(Guid AccountId, Passkey Passkey)> _passkeys = [];

    private readonly List<(Guid AccountId, ExternalLogin Login)> _logins = [];

    public IReadOnlyList<Account> All => _accounts;

    public void Add(Account account) => _accounts.Add(account);

    public IReadOnlyList<(Guid AccountId, ExternalLogin Login)> AllExternalLogins => _logins;

    public IReadOnlyList<(Guid AccountId, Passkey Passkey)> AllPasskeys => _passkeys;

    public Task<bool> EmailInUseAsync(
        string email,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_accounts.Any(a => a.Email == email));

    public Task<bool> RegisterAsync(
        Account account,
        Passkey passkey,
        Household household,
        CancellationToken cancellationToken = default
    )
    {
        if (_accounts.Any(a => a.Email == account.Email))
            return Task.FromResult(false);

        _accounts.Add(account);
        households.Add(household);
        _passkeys.Add((account.Id, passkey));
        return Task.FromResult(true);
    }

    public Task<bool> RegisterAsync(
        Account account,
        ExternalLogin login,
        Household household,
        CancellationToken cancellationToken = default
    )
    {
        if (
            _accounts.Any(a => a.Email == account.Email)
            || _logins.Any(l => SameLogin(l.Login, login))
        )
            return Task.FromResult(false);

        _accounts.Add(account);
        households.Add(household);
        _logins.Add((account.Id, login));
        return Task.FromResult(true);
    }

    public Task<Account?> FindByExternalLoginAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    )
    {
        var owner = _logins.FirstOrDefault(l =>
            l.Login.Provider == provider && l.Login.Subject == subject
        );
        return Task.FromResult(_accounts.FirstOrDefault(a => a.Id == owner.AccountId));
    }

    public Task<IReadOnlyList<ExternalLogin>> ExternalLoginsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ExternalLogin>>([
            .. _logins.Where(l => l.AccountId == accountId).Select(l => l.Login),
        ]);

    public Task<bool> AddExternalLoginAsync(
        Guid accountId,
        ExternalLogin login,
        CancellationToken cancellationToken = default
    )
    {
        if (_logins.Any(l => SameLogin(l.Login, login)))
            return Task.FromResult(false);

        _logins.Add((accountId, login));
        return Task.FromResult(true);
    }

    private static bool SameLogin(ExternalLogin a, ExternalLogin b) =>
        a.Provider == b.Provider && a.Subject == b.Subject;

    public Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_accounts.FirstOrDefault(a => a.Id == id));

    public Task<Account?> FindByPasskeyAsync(
        byte[] credentialId,
        CancellationToken cancellationToken = default
    )
    {
        var owner = _passkeys.FirstOrDefault(p =>
            p.Passkey.CredentialId.AsSpan().SequenceEqual(credentialId)
        );
        return Task.FromResult(_accounts.FirstOrDefault(a => a.Id == owner.AccountId));
    }

    public Task<IReadOnlyList<Passkey>> PasskeysAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Passkey>>([
            .. _passkeys.Where(p => p.AccountId == accountId).Select(p => p.Passkey),
        ]);

    public Task<Passkey?> FindPasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _passkeys
                .Where(p =>
                    p.AccountId == accountId
                    && p.Passkey.CredentialId.AsSpan().SequenceEqual(credentialId)
                )
                .Select(p => p.Passkey)
                .FirstOrDefault()
        );

    public Task<bool> RecordPasskeyUseAsync(
        Guid accountId,
        Passkey passkey,
        CancellationToken cancellationToken = default
    )
    {
        var index = _passkeys.FindIndex(p =>
            p.AccountId == accountId
            && p.Passkey.CredentialId.AsSpan().SequenceEqual(passkey.CredentialId)
        );
        if (index < 0)
            return Task.FromResult(false);

        _passkeys[index] = (
            accountId,
            _passkeys[index].Passkey with
            {
                SignCount = passkey.SignCount,
                IsUserVerified = passkey.IsUserVerified,
                IsBackedUp = passkey.IsBackedUp,
                Name = passkey.Name,
            }
        );
        return Task.FromResult(true);
    }

    public Task<bool> RemovePasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _passkeys.RemoveAll(p =>
                p.AccountId == accountId
                && p.Passkey.CredentialId.AsSpan().SequenceEqual(credentialId)
            ) > 0
        );
}
