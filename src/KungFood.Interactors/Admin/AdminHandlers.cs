using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Admin;

[WolverineHandler]
public static class AdminHandlers
{
    public static async Task<Result<bool>> Handle(
        IsInstanceAdmin query,
        IInstanceAdminRepository admins,
        CancellationToken cancellationToken
    ) => Result.Ok(await admins.IsAsync(query.AccountId, cancellationToken));

    public static async Task<Result<AdminOverviewSummary>> Handle(
        GetAdminOverview query,
        IInstanceAdminRepository admins,
        CancellationToken cancellationToken
    ) => Result.Ok(new AdminOverviewSummary(await admins.CountAsync(cancellationToken)));

    public static async Task<Result<AdminAccountPage>> Handle(
        ListAdminAccounts query,
        IAdminAccountRepository accounts,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            await accounts.ListAsync(
                (query.Search ?? "").Trim(),
                Math.Clamp(query.Page, 1, int.MaxValue / AdminAccountPage.Size),
                AdminAccountPage.Size,
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        RecordSignIn command,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        await accounts.RecordSignInAsync(command.AccountId, time.GetUtcNow(), cancellationToken);
        return Result.Ok();
    }

    public static async Task<Result<AdminActionPage>> Handle(
        ListAdminActions query,
        IAdminActions actions,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            await actions.ListAsync(
                query.Admin,
                query.Target,
                Math.Clamp(query.Page, 1, int.MaxValue / AdminActionPage.Size),
                AdminActionPage.Size,
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        GrantAdmin command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        return RecentSignIn.Holds(command.SignedInAt, now)
            ? Outcome(
                await admins.GrantAsync(command.AdminId, command.AccountId, now, cancellationToken)
            )
            : Result.Fail(new SignInAgain());
    }

    public static async Task<Result> Handle(
        RevokeAdmin command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        return RecentSignIn.Holds(command.SignedInAt, now)
            ? Outcome(
                await admins.RevokeAsync(command.AdminId, command.AccountId, now, cancellationToken)
            )
            : Result.Fail(new SignInAgain());
    }

    public static async Task<Result> Handle(
        DisableAccount command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        Outcome(
            await admins.DisableAsync(
                command.AdminId,
                command.AccountId,
                time.GetUtcNow(),
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        EnableAccount command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        Outcome(
            await admins.EnableAsync(
                command.AdminId,
                command.AccountId,
                time.GetUtcNow(),
                cancellationToken
            )
        );

    public static async Task<Result<SignUpMode>> Handle(
        GetSignUpMode query,
        IServerSettingsRepository settings,
        CancellationToken cancellationToken
    ) => Result.Ok(await settings.SignUpModeAsync(cancellationToken));

    public static async Task<Result> Handle(
        SetSignUpMode command,
        IServerSettingsRepository settings,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        await settings.SetSignUpModeAsync(
            command.AdminId,
            command.Mode,
            time.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    private static Result Outcome(AdminChange change) =>
        change switch
        {
            AdminChange.Changed or AdminChange.Unchanged => Result.Ok(),
            AdminChange.NoSuchAccount => Result.Fail(new NoSuchAccount()),
            AdminChange.LastAdmin => Result.Fail(new LastAdmin()),
            AdminChange.OwnAccount => Result.Fail(new DisableOwnAccount()),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
}
