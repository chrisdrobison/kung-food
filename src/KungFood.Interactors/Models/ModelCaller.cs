using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Interactors.Models;

/// <summary>
/// How a handler asks a model for a typed answer on a household's behalf: it refuses a household at its
/// cap before anything is sent, records what a call used, and turns the gateway's outcomes into refusals.
/// A handler takes it as a parameter. The answer is a proposal for a person to accept, never saved as it is.
/// </summary>
public sealed class ModelCaller(
    IModelGateway gateway,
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
        var budget = await budgets.ForHouseholdAsync(caller.HouseholdId, cancellationToken);
        var month = new UsageMonth(clock.GetUtcNow());
        var spent = await usage.SpendAsync(caller.HouseholdId, month, cancellationToken);
        if (budget.IsSpent(spent.CostUsd))
            return Result.Fail<ModelAnswer<T>>(
                new ModelBudgetSpent(spent.CostUsd, budget.MonthlyCapUsd)
            );
        if (await ceilings.SavedAsync(cancellationToken) is { } saved)
        {
            var total = await ceilings.SpendAsync(month, cancellationToken);
            if (new ModelCeiling(saved).IsReached(total))
                return Result.Fail<ModelAnswer<T>>(new ModelCeilingReached(total, saved));
        }

        var outcome =
            attachments.Count == 0
                ? await gateway.AskAsync<T>(capability, instructions, input, cancellationToken)
                : await gateway.AskAsync<T>(
                    capability,
                    instructions,
                    input,
                    attachments,
                    cancellationToken
                );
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
            _ => Result.Fail<ModelAnswer<T>>(new ModelUnavailable(outcome.Reason!)),
        };
    }
}
