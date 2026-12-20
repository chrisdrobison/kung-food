using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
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

    public static async Task<Result<AdminHouseholdPage>> Handle(
        ListAdminHouseholds query,
        IAdminHouseholdRepository households,
        ModelBudgets budgets,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            await households.ListAsync(
                (query.Search ?? "").Trim(),
                query.Sort,
                Math.Clamp(query.Page, 1, int.MaxValue / AdminHouseholdPage.Size),
                AdminHouseholdPage.Size,
                new UsageMonth(time.GetUtcNow()),
                (await budgets.DefaultAsync(cancellationToken)).MonthlyCapUsd,
                cancellationToken
            )
        );

    public static async Task<Result<ServerSettingsSummary>> Handle(
        GetServerSettings query,
        ModelBudgets budgets,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            new ServerSettingsSummary((await budgets.DefaultAsync(cancellationToken)).MonthlyCapUsd)
        );

    public static async Task<Result> Handle(
        SetModelBudgetDefault command,
        IModelBudgetRepository budgets,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        ModelBudget.IsValidAmount(command.Usd)
            ? Outcome(
                await budgets.SetDefaultAsync(
                    command.AdminId,
                    command.Usd,
                    time.GetUtcNow(),
                    cancellationToken
                )
            )
            : Result.Fail(new BudgetInvalid());

    public static async Task<Result> Handle(
        SetHouseholdModelBudget command,
        IModelBudgetRepository budgets,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        command.Usd is { } usd && !ModelBudget.IsValidAmount(usd)
            ? Result.Fail(new BudgetInvalid())
            : Outcome(
                await budgets.SetHouseholdAsync(
                    command.AdminId,
                    command.HouseholdId,
                    command.Usd,
                    time.GetUtcNow(),
                    cancellationToken
                )
            );

    public static async Task<Result> Handle(
        SuspendHousehold command,
        IAdminHouseholdRepository households,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        Outcome(
            await households.SetSuspendedAsync(
                command.AdminId,
                command.HouseholdId,
                true,
                time.GetUtcNow(),
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        ResumeHousehold command,
        IAdminHouseholdRepository households,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        Outcome(
            await households.SetSuspendedAsync(
                command.AdminId,
                command.HouseholdId,
                false,
                time.GetUtcNow(),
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

    public static async Task<Result<IReadOnlyList<OpenSignUpInvite>>> Handle(
        ListSignUpInvites query,
        ISignUpInviteRepository invites,
        TimeProvider time,
        CancellationToken cancellationToken
    ) => Result.Ok(await invites.ListOpenAsync(time.GetUtcNow(), cancellationToken));

    public static async Task<Result<MadeSignUpInvite>> Handle(
        MakeSignUpInvite command,
        ISignUpInviteRepository invites,
        IAccountRepository accounts,
        IEmailSender mail,
        TimeProvider time,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var email = AccountRules.CleanEmail(command.Email);
        if (email.Length > 0 && !AccountRules.IsEmail(email))
            return Result.Fail<MadeSignUpInvite>(new EmailInvalid());
        if (command.SendEmail && email.Length == 0)
            return Result.Fail<MadeSignUpInvite>(new SignUpInviteNotEmailable());

        var issued = SignUpInviteRules.Issue(
            Guid.CreateVersion7(),
            email.Length == 0 ? null : email,
            command.AdminId,
            time.GetUtcNow()
        );
        await invites.SaveAsync(
            issued.Invite,
            SignUpInviteRules.HashOf(issued.Token)!,
            cancellationToken
        );

        var emailed = false;
        if (command.SendEmail)
        {
            try
            {
                var admin = await accounts.FindAsync(command.AdminId, cancellationToken);
                await mail.SendAsync(
                    SignUpInviteRules.MailFor(
                        email,
                        admin?.DisplayName ?? "An admin",
                        SignUpInviteRules.LinkTo(command.PageAddress, issued.Token),
                        issued.Invite.ExpiresAt
                    ),
                    cancellationToken
                );
                emailed = true;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Only the kind of failure: the exception's own text could carry the address or the link.
                logs.CreateLogger("KungFood.Interactors.Admin.AdminHandlers")
                    .LogWarning(
                        "A sign-up invite email for invite {InviteId} was not sent: {Failure}",
                        issued.Invite.Id,
                        e.GetType().Name
                    );
            }
        }

        return Result.Ok(
            new MadeSignUpInvite(issued.Invite.Id, issued.Token, issued.Invite.ExpiresAt, emailed)
        );
    }

    public static async Task<Result> Handle(
        RevokeSignUpInvite command,
        ISignUpInviteRepository invites,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        await invites.RevokeAsync(
            command.AdminId,
            command.InviteId,
            time.GetUtcNow(),
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchSignUpInvite());

    private static Result Outcome(AdminChange change) =>
        change switch
        {
            AdminChange.Changed or AdminChange.Unchanged => Result.Ok(),
            AdminChange.NoSuchAccount => Result.Fail(new NoSuchAccount()),
            AdminChange.NoSuchHousehold => Result.Fail(new NoSuchHousehold()),
            AdminChange.LastAdmin => Result.Fail(new LastAdmin()),
            AdminChange.OwnAccount => Result.Fail(new DisableOwnAccount()),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
}
