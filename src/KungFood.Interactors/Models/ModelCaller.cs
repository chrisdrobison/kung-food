using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Interactors.Models;

/// <summary>
/// Asks a model for a typed answer on a household's behalf: refuses a household at its cap before anything is sent, and records what a call
/// used. A household with a key of its own is asked with that key, and never with the server's.
/// </summary>
public sealed class ModelCaller(
    IModelGateway gateway,
    IHouseholdModelKeyRepository keys,
    IModelUsageRepository usage,
    ModelBudgets budgets,
    IModelCeilingRepository ceilings,
    TimeProvider clock
)
{
    public Task<Result<ModelAnswer<T>>> AskAsync<T>(
        Caller caller,
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    ) => AskAsync<T>(caller, capability, instructions, input, [], cancellationToken);

    public async Task<Result<ModelAnswer<T>>> AskAsync<T>(
        Caller caller,
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        var budget = await budgets.GetHouseholdBudgetAsync(caller.HouseholdId, cancellationToken);
        var month = new UsageMonth(clock.GetUtcNow());
        var spent = await usage.GetSpendAsync(caller.HouseholdId, month, cancellationToken);
        if (budget.IsSpent(spent.CostUsd))
            return Result.Fail<ModelAnswer<T>>(
                new ModelBudgetSpent(spent.CostUsd, budget.MonthlyCapUsd)
            );
        if (await ceilings.FindSavedCeilingAsync(cancellationToken) is { } saved)
        {
            var total = await ceilings.GetTotalSpendAsync(month, cancellationToken);
            if (new ModelCeiling(saved).IsReached(total))
                return Result.Fail<ModelAnswer<T>>(new ModelCeilingReached(total, saved));
        }

        var own = await keys.FindAsync(caller.HouseholdId, cancellationToken);
        ModelOutcome<T> outcome;
        if (own is null)
            outcome =
                attachments.Count == 0
                    ? await gateway.AskAsync<T>(capability, instructions, input, cancellationToken)
                    : await gateway.AskAsync<T>(
                        capability,
                        instructions,
                        input,
                        attachments,
                        cancellationToken
                    );
        else if (own.Key is { } key)
            outcome = await gateway.AskWithHouseholdKeyAsync<T>(
                key,
                capability,
                instructions,
                input,
                attachments,
                cancellationToken
            );
        else
            outcome = ModelOutcome<T>.KeyNotUsable(HouseholdModelKeyFault.NeedsSavingAgain);
        if (outcome.Usage is { } used)
            await usage.AddAsync(
                caller.HouseholdId,
                new ModelCall(
                    Guid.CreateVersion7(),
                    capability,
                    used.Model,
                    used.InputTokens,
                    used.OutputTokens,
                    used.CostUsd,
                    clock.GetUtcNow(),
                    caller.AccountId
                ),
                cancellationToken
            );

        return outcome.Kind switch
        {
            ModelOutcomeKind.Answered => Result.Ok(outcome.Answer!),
            ModelOutcomeKind.NonConforming => Result.Fail<ModelAnswer<T>>(
                new ModelAnswerNotUsable(outcome.Reason!)
            ),
            ModelOutcomeKind.KeyNotUsable => Result.Fail<ModelAnswer<T>>(
                new HouseholdModelKeyNotUsable(outcome.Fault!.Value)
            ),
            _ => Result.Fail<ModelAnswer<T>>(new ModelUnavailable(outcome.Reason!)),
        };
    }
}
