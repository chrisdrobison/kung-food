using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Models;

[WolverineHandler]
public static class ModelsHandlers
{
    public static async Task<ModelUsageSummary> Handle(
        GetModelUsage query,
        IModelUsageRepository usage,
        ModelBudgets budgets,
        IModelCeilingRepository ceilings,
        IModelGateway gateway,
        IHouseholdModelKeyRepository keys,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var budget = await budgets.GetHouseholdBudgetAsync(
            query.Caller.HouseholdId,
            cancellationToken
        );
        var month = new UsageMonth(clock.GetUtcNow());
        var spend = await usage.GetSpendAsync(query.Caller.HouseholdId, month, cancellationToken);
        var paused =
            await ceilings.FindSavedCeilingAsync(cancellationToken) is { } saved
            && new ModelCeiling(saved).IsReached(
                await ceilings.GetTotalSpendAsync(month, cancellationToken)
            );
        return new ModelUsageSummary(
            spend.CostUsd,
            budget.MonthlyCapUsd,
            spend.Calls,
            month.Start,
            month.End,
            await keys.FindAsync(query.Caller.HouseholdId, cancellationToken) is not null
                || gateway.IsConfigured,
            budget.IsSpent(spend.CostUsd),
            paused
        );
    }

    public static async Task<Result<SavedHouseholdModelKey?>> Handle(
        GetHouseholdModelKey query,
        IHouseholdRepository households,
        IHouseholdModelKeyRepository keys,
        CancellationToken cancellationToken
    )
    {
        var owner = await CheckIsOwnerAsync(query.Caller, households, cancellationToken);
        if (owner.IsFailed)
            return owner.ToResult<SavedHouseholdModelKey?>();
        var stored = await keys.FindAsync(query.Caller.HouseholdId, cancellationToken);
        return Result.Ok(stored?.Saved);
    }

    public static async Task<Result<SavedHouseholdModelKey>> Handle(
        SaveHouseholdModelKey command,
        IHouseholdRepository households,
        IHouseholdModelKeyRepository keys,
        IPublicWeb web,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var owner = await CheckIsOwnerAsync(command.Caller, households, cancellationToken);
        if (owner.IsFailed)
            return owner.ToResult<SavedHouseholdModelKey>();
        if (
            HouseholdModelKey.TryMake(
                command.Provider,
                command.Key,
                command.Region,
                command.Address,
                command.Model,
                out var made
            ) is
            { } problem
        )
            return Result.Fail<SavedHouseholdModelKey>(
                new ModelKeyInvalid(problem.Field, problem.Reason)
            );
        if (
            made!.Address is { } address
            && !await web.LeadsToPublicAsync(new Uri(address), cancellationToken)
        )
            return Result.Fail<SavedHouseholdModelKey>(
                new ModelKeyInvalid(ModelKeyField.Address, ModelKeyProblemReason.NotPublic)
            );

        return Result.Ok(
            await keys.SaveAsync(
                command.Caller.HouseholdId,
                made!,
                clock.GetUtcNow(),
                cancellationToken
            )
        );
    }

    public static async Task<Result> Handle(
        RemoveHouseholdModelKey command,
        IHouseholdRepository households,
        IHouseholdModelKeyRepository keys,
        CancellationToken cancellationToken
    )
    {
        var owner = await CheckIsOwnerAsync(command.Caller, households, cancellationToken);
        if (owner.IsFailed)
            return owner;
        await keys.RemoveAsync(command.Caller.HouseholdId, cancellationToken);
        return Result.Ok();
    }

    /// <summary>Refuses a household that is not there, then a caller who does not own it.</summary>
    private static async Task<Result> CheckIsOwnerAsync(
        Caller caller,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (await households.FindAsync(caller.HouseholdId, cancellationToken) is not { } household)
            return Result.Fail(new NoSuchHousehold());
        return household.IsOwnedBy(caller.AccountId) ? Result.Ok() : Result.Fail(new NotAnOwner());
    }
}
