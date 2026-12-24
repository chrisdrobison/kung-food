using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Domain.Storage;
using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Admin;

[WolverineHandler]
public static class AdminHandlers
{
    /// <summary>Raises the time limit of household deletion, which outlasts Wolverine's one-minute default.</summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType != typeof(PurgeHousehold))
            return;

        chain.ExecutionTimeoutInSeconds = (int)TimeSpan.FromHours(1).TotalSeconds;
        chain
            .OnAnyException()
            .RetryWithCooldown(
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(2)
            )
            .Then.ScheduleRetry(
                TimeSpan.FromMinutes(10),
                TimeSpan.FromHours(1),
                TimeSpan.FromHours(6)
            );
    }

    public static async Task<Result<bool>> Handle(
        IsInstanceAdmin query,
        IInstanceAdminRepository admins,
        CancellationToken cancellationToken
    ) => Result.Ok(await admins.IsAdminAsync(query.AccountId, cancellationToken));

    public static async Task<Result<AdminOverviewSummary>> Handle(
        GetAdminOverview query,
        IAdminOverviewRepository overview,
        IInstanceAdminRepository admins,
        IServerSettingsRepository settings,
        IModelCeilingRepository ceilings,
        ISignUpInviteRepository invites,
        IStorageCheckRepository checks,
        ModelBudgets budgets,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var now = clock.GetUtcNow();
        var month = new UsageMonth(now);
        var counts = await overview.GetCountsAsync(month, cancellationToken);
        var defaultBudgetUsd = (
            await budgets.GetDefaultBudgetAsync(cancellationToken)
        ).MonthlyCapUsd;
        var defaultQuota = await quotas.GetDefaultQuotaAsync(cancellationToken);
        var households = (await overview.ListHouseholdUseAsync(month, cancellationToken)).Select(
            h => h.ApplyDefaults(defaultBudgetUsd, defaultQuota)
        );
        return Result.Ok(
            new AdminOverviewSummary(
                counts.Accounts,
                counts.DisabledAccounts,
                await admins.CountAsync(cancellationToken),
                counts.Households,
                counts.SuspendedHouseholds,
                await settings.GetSignUpModeAsync(cancellationToken),
                (await invites.ListOpenAsync(now, cancellationToken)).Count,
                counts.StorageUsedBytes,
                counts.SpendUsd,
                month.Start,
                await ceilings.FindSavedCeilingAsync(cancellationToken),
                await checks.FindLatestAsync(StorageCheckKind.Reconcile, cancellationToken),
                HouseholdCheckRules.ChooseHouseholds(households)
            )
        );
    }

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
        StorageQuotas quotas,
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
                (await budgets.GetDefaultBudgetAsync(cancellationToken)).MonthlyCapUsd,
                await quotas.GetDefaultQuotaAsync(cancellationToken),
                cancellationToken
            )
        );

    public static async Task<Result<AdminHousehold>> Handle(
        GetAdminHousehold query,
        IAdminHouseholdRepository households,
        ModelBudgets budgets,
        StorageQuotas quotas,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(
            query.Id,
            new UsageMonth(time.GetUtcNow()),
            (await budgets.GetDefaultBudgetAsync(cancellationToken)).MonthlyCapUsd,
            await quotas.GetDefaultQuotaAsync(cancellationToken),
            cancellationToken
        )
            is { } household
            ? Result.Ok(household)
            : Result.Fail<AdminHousehold>(new NoSuchHousehold());

    public static async Task<Result<ServerSettingsSummary>> Handle(
        GetServerSettings query,
        ModelBudgets budgets,
        StorageQuotas quotas,
        IModelCeilingRepository ceilings,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            new ServerSettingsSummary(
                (await budgets.GetDefaultBudgetAsync(cancellationToken)).MonthlyCapUsd,
                (await quotas.GetDefaultQuotaAsync(cancellationToken)).LimitBytes is { } bytes
                    ? (int)(bytes / StorageQuota.BytesPerMegabyte)
                    : null,
                await ceilings.FindSavedCeilingAsync(cancellationToken)
            )
        );

    public static async Task<Result> Handle(
        SetServerSettings command,
        IModelBudgetRepository budgets,
        IStorageQuotaRepository quotas,
        IModelCeilingRepository ceilings,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        if (!ModelBudget.IsValidAmount(command.ModelBudgetUsd))
            return Result.Fail(new BudgetInvalid());
        if (command.StorageQuotaMb is { } mb && !StorageQuota.IsValidMegabytes(mb))
            return Result.Fail(new StorageQuotaInvalid());
        if (command.ModelCeilingUsd is { } ceiling && !ModelBudget.IsValidAmount(ceiling))
            return Result.Fail(new BudgetInvalid());

        var now = time.GetUtcNow();
        var budget = ToResult(
            await budgets.SetDefaultAsync(
                command.AdminId,
                command.ModelBudgetUsd,
                now,
                cancellationToken
            )
        );
        if (budget.IsFailed)
            return budget;

        var quota = ToResult(
            await quotas.SetDefaultAsync(
                command.AdminId,
                command.StorageQuotaMb ?? 0,
                now,
                cancellationToken
            )
        );
        return quota.IsFailed
            ? quota
            : ToResult(
                await ceilings.SetAsync(
                    command.AdminId,
                    command.ModelCeilingUsd,
                    now,
                    cancellationToken
                )
            );
    }

    public static async Task<Result> Handle(
        SetHouseholdStorageQuota command,
        IStorageQuotaRepository quotas,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        command.Mb is { } mb && !StorageQuota.IsValidMegabytes(mb)
            ? Result.Fail(new StorageQuotaInvalid())
            : ToResult(
                await quotas.SetHouseholdQuotaAsync(
                    command.AdminId,
                    command.HouseholdId,
                    command.Mb ?? 0,
                    time.GetUtcNow(),
                    cancellationToken
                )
            );

    public static async Task<Result> Handle(
        ClearHouseholdStorageQuota command,
        IStorageQuotaRepository quotas,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        ToResult(
            await quotas.SetHouseholdQuotaAsync(
                command.AdminId,
                command.HouseholdId,
                null,
                time.GetUtcNow(),
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        SetHouseholdModelBudget command,
        IModelBudgetRepository budgets,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        command.Usd is { } usd && !ModelBudget.IsValidAmount(usd)
            ? Result.Fail(new BudgetInvalid())
            : ToResult(
                await budgets.SetHouseholdBudgetAsync(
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
        ToResult(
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
        ToResult(
            await households.SetSuspendedAsync(
                command.AdminId,
                command.HouseholdId,
                false,
                time.GetUtcNow(),
                cancellationToken
            )
        );

    public static async Task<(Result, OutgoingMessages)> Handle(
        DeleteSuspendedHousehold command,
        IAdminHouseholdRepository households,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        if (!SignInRecency.IsRecent(command.SignedInAt, now))
            return (Result.Fail(new RecentSignInRequired()), []);

        var change = await households.RequestDeletionAsync(
            command.HouseholdId,
            command.Name,
            now,
            cancellationToken
        );
        return change is AdminActionResult.Changed or AdminActionResult.Unchanged
            ? (Result.Ok(), [new PurgeHousehold(command.HouseholdId, command.AdminId)])
            : (ToResult(change), []);
    }

    public static async Task<Result<AccountDeletionPreview>> Handle(
        GetAccountDeletionPreview query,
        IAccountDeletionRepository deletions,
        CancellationToken cancellationToken
    ) =>
        await deletions.PreviewAsync(query.AccountId, cancellationToken) is { } preview
            ? Result.Ok(preview)
            : Result.Fail<AccountDeletionPreview>(new NoSuchAccount());

    public static async Task<(Result, OutgoingMessages)> Handle(
        DeleteAccount command,
        IAccountDeletionRepository deletions,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        if (!SignInRecency.IsRecent(command.SignedInAt, now))
            return (Result.Fail(new RecentSignInRequired()), []);

        var deleted = await deletions.DeleteAsync(
            command.ActorId,
            command.AccountId,
            command.Email,
            now,
            cancellationToken
        );
        return deleted.Change == AdminActionResult.Changed
            ? (
                Result.Ok(),
                [
                    .. deleted.HouseholdIds.Select(id => new PurgeHousehold(
                        id,
                        command.ActorId,
                        deleted.ActorEmail
                    )),
                ]
            )
            : (ToResult(deleted.Change), []);
    }

    public static async Task Handle(
        PurgeHousehold command,
        IAdminHouseholdRepository households,
        HouseholdFiles files,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        if (!await households.IsDeletingAsync(command.HouseholdId, cancellationToken))
            return;

        await files.RemoveAllAsync(command.HouseholdId, cancellationToken);
        await households.DeleteAsync(
            command.AdminId,
            command.AdminEmail,
            command.HouseholdId,
            time.GetUtcNow(),
            cancellationToken
        );
    }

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
        IAdminActionRepository actions,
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
        return SignInRecency.IsRecent(command.SignedInAt, now)
            ? ToResult(
                await admins.GrantAsync(command.AdminId, command.AccountId, now, cancellationToken)
            )
            : Result.Fail(new RecentSignInRequired());
    }

    public static async Task<Result> Handle(
        RevokeAdmin command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        return SignInRecency.IsRecent(command.SignedInAt, now)
            ? ToResult(
                await admins.RevokeAsync(command.AdminId, command.AccountId, now, cancellationToken)
            )
            : Result.Fail(new RecentSignInRequired());
    }

    public static async Task<Result> Handle(
        DisableAccount command,
        IInstanceAdminRepository admins,
        TimeProvider time,
        CancellationToken cancellationToken
    ) =>
        ToResult(
            await admins.DisableAccountAsync(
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
        ToResult(
            await admins.EnableAccountAsync(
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
    ) => Result.Ok(await settings.GetSignUpModeAsync(cancellationToken));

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

    public static async Task<Result<CreateSignUpInviteResult>> Handle(
        CreateSignUpInvite command,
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
            return Result.Fail<CreateSignUpInviteResult>(new EmailInvalid());
        if (command.SendEmail && email.Length == 0)
            return Result.Fail<CreateSignUpInviteResult>(new SignUpInviteNotEmailable());

        var issued = SignUpInviteRules.Issue(
            Guid.CreateVersion7(),
            email.Length == 0 ? null : email,
            command.AdminId,
            time.GetUtcNow()
        );
        await invites.AddAsync(
            issued.Invite,
            SignUpInviteRules.HashToken(issued.Token)!,
            cancellationToken
        );

        var emailed = false;
        if (command.SendEmail)
        {
            try
            {
                var admin = await accounts.FindAsync(command.AdminId, cancellationToken);
                await mail.SendAsync(
                    SignUpInviteRules.BuildInviteMail(
                        email,
                        admin?.DisplayName ?? "An admin",
                        SignUpInviteRules.BuildInviteLink(command.PageAddress, issued.Token),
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
            new CreateSignUpInviteResult(
                issued.Invite.Id,
                issued.Token,
                issued.Invite.ExpiresAt,
                emailed
            )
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

    private static Result ToResult(AdminActionResult change) =>
        change switch
        {
            AdminActionResult.Changed or AdminActionResult.Unchanged => Result.Ok(),
            AdminActionResult.NoSuchAccount => Result.Fail(new NoSuchAccount()),
            AdminActionResult.NoSuchHousehold => Result.Fail(new NoSuchHousehold()),
            AdminActionResult.LastAdmin => Result.Fail(new LastAdmin()),
            AdminActionResult.NotSuspended => Result.Fail(new HouseholdNotSuspended()),
            AdminActionResult.NameMismatch => Result.Fail(new HouseholdNameMismatch()),
            AdminActionResult.EmailMismatch => Result.Fail(new AccountEmailMismatch()),
            AdminActionResult.OwnAccount => Result.Fail(new CannotDisableOwnAccount()),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
}
