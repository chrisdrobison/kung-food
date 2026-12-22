using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using Microsoft.AspNetCore.Identity;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>ASP.NET Core Identity's user and passkey store, answered through the message bus.</summary>
internal sealed class AccountStore(IMessageBus bus)
    : IUserStore<SessionAccount>,
        IUserPasskeyStore<SessionAccount>
{
    public Task<string> GetUserIdAsync(SessionAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString());

    public Task<string?> GetUserNameAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    ) => Task.FromResult<string?>(user.Email);

    public Task<string?> GetNormalizedUserNameAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    ) => Task.FromResult<string?>(user.Email);

    public Task SetUserNameAsync(
        SessionAccount user,
        string? userName,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public Task SetNormalizedUserNameAsync(
        SessionAccount user,
        string? normalizedName,
        CancellationToken cancellationToken
    ) => Task.CompletedTask;

    public Task<IdentityResult> CreateAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public Task<IdentityResult> UpdateAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    ) => Task.FromResult(IdentityResult.Success);

    public Task<IdentityResult> DeleteAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public async Task<SessionAccount?> FindByIdAsync(
        string userId,
        CancellationToken cancellationToken
    )
    {
        if (!Guid.TryParse(userId, out var id))
            return null;

        var found = await bus.InvokeAsync<Result<Account>>(new GetAccount(id), cancellationToken);
        return found.IsSuccess ? found.Value.ToSession() : null;
    }

    public Task<SessionAccount?> FindByNameAsync(
        string normalizedUserName,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public async Task AddOrUpdatePasskeyAsync(
        SessionAccount user,
        UserPasskeyInfo passkey,
        CancellationToken cancellationToken
    )
    {
        var recorded = await bus.InvokeAsync<Result>(
            new RecordPasskeyUse(user.Id, passkey.ToDomain()),
            cancellationToken
        );
        if (recorded.HasError<NoSuchPasskey>())
            throw new NotSupportedException(
                "A passkey can only be added by registering an account."
            );
    }

    public async Task<IList<UserPasskeyInfo>> GetPasskeysAsync(
        SessionAccount user,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Passkey>>>(
            new ListPasskeys(user.Id),
            cancellationToken
        );
        return [.. listed.Value.Select(p => p.ToIdentity())];
    }

    public async Task<SessionAccount?> FindByPasskeyIdAsync(
        byte[] credentialId,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<Account>>(
            new FindAccountByPasskey(credentialId),
            cancellationToken
        );
        return found.IsSuccess ? found.Value.ToSession() : null;
    }

    public async Task<UserPasskeyInfo?> FindPasskeyAsync(
        SessionAccount user,
        byte[] credentialId,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<Passkey>>(
            new GetPasskey(user.Id, credentialId),
            cancellationToken
        );
        return found.IsSuccess ? found.Value.ToIdentity() : null;
    }

    public async Task RemovePasskeyAsync(
        SessionAccount user,
        byte[] credentialId,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemovePasskey(user.Id, credentialId),
            cancellationToken
        );
        if (removed.IsFailed && !removed.HasError<NoSuchPasskey>())
            throw new InvalidOperationException("The passkey could not be removed.");
    }

    public void Dispose() { }
}
