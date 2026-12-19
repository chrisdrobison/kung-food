using FluentResults;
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
}
