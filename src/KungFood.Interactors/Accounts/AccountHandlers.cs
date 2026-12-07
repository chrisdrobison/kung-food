using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Accounts;

[WolverineHandler]
public static class AccountHandlers
{
    public static async Task<Result<Account>> Handle(
        StartRegistration command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        var displayName = AccountRules.CleanDisplayName(command.DisplayName);

        if (Refusal(email, displayName) is { } refusal)
            return Result.Fail<Account>(refusal);

        if (await accounts.EmailInUseAsync(email, cancellationToken))
            return Result.Fail<Account>(new EmailTaken());

        return Result.Ok(new Account(Guid.CreateVersion7(), email, displayName));
    }

    public static async Task<Result> Handle(
        RegisterAccount command,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        var displayName = AccountRules.CleanDisplayName(command.DisplayName);

        if (Refusal(email, displayName) is { } refusal)
            return Result.Fail(refusal);

        var account = new Account(command.Id, email, displayName);
        var household = Household.StartedBy(account, Guid.CreateVersion7());

        return await accounts.RegisterAsync(account, command.Passkey, household, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new EmailTaken());
    }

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
    ) => Result.Ok(await accounts.PasskeysAsync(query.AccountId, cancellationToken));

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
        await accounts.RemovePasskeyAsync(
            command.AccountId,
            command.CredentialId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchPasskey());

    private static Error? Refusal(string email, string displayName)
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
