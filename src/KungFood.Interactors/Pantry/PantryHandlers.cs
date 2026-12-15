using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Pantry;

[WolverineHandler]
public static class PantryHandlers
{
    public static async Task<Result<PantryView>> Handle(
        GetPantry query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            PantryRules.View(
                await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );

    public static Task<Result<PantryView>> Handle(
        AddPantryLocation command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.AddLocation(current, Guid.CreateVersion7(), command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RenamePantryLocation command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RenameLocation(current, command.LocationId, command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        ReorderPantryLocations command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.Reorder(current, command.LocationIds),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RemovePantryLocation command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveLocation(current, command.LocationId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        StockPantryFood command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());
        if ((await foods.GetAsync(cancellationToken)).Find(command.FoodId ?? "") is not { } food)
            return Result.Fail<PantryView>(new PantryFoodUnknown());

        return await ChangeAsync(
            command.Caller,
            current =>
                PantryRules.AddStock(
                    current,
                    command.LocationId,
                    Guid.CreateVersion7(),
                    food.Id,
                    command.State,
                    amount
                ),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static async Task<Result<PantryView>> Handle(
        StockFoodsInPantry command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var catalogue = await foods.GetAsync(cancellationToken);
        if (command.Entries.Any(e => catalogue.Find(e.FoodId ?? "") is null))
            return Result.Fail<PantryView>(new PantryFoodUnknown());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.StockFoods(current, command.Entries, Guid.CreateVersion7),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        SetPantryStockState command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.SetState(current, command.StockId, command.State),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        SetPantryStockAmount command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.SetAmount(current, command.StockId, amount),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        RemovePantryStock command,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveStock(current, command.StockId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    // A change that gives nothing to keep and no refusal found nothing to change: the pantry is read as it is, with no new version.
    private static async Task<Result<PantryView>> ChangeAsync(
        Caller caller,
        Func<HouseholdPantry, PantryChange> change,
        IPantryRepository pantry,
        IHouseholdNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        PantryProblem? refused = null;
        var kept = await pantry.UpdateAsync(
            caller.HouseholdId,
            current =>
            {
                var made = change(current);
                refused = made.Problem;
                return made.Changed;
            },
            cancellationToken
        );
        if (refused is { } problem)
            return Result.Fail<PantryView>(ErrorOf(problem));

        var catalogue = await foods.GetAsync(cancellationToken);
        if (kept is null)
            return Result.Ok(
                PantryRules.View(
                    await pantry.GetAsync(caller.HouseholdId, cancellationToken),
                    catalogue
                )
            );

        await notices.ChangedAsync(
            caller.HouseholdId,
            LiveEntity.Pantry,
            kept.Version,
            cancellationToken
        );
        return Result.Ok(PantryRules.View(kept, catalogue));
    }

    private static Error ErrorOf(PantryProblem problem) =>
        problem switch
        {
            PantryProblem.NameMissing or PantryProblem.NameTooLong => new PantryNameInvalid(
                problem
            ),
            PantryProblem.NameTaken => new PantryNameTaken(),
            PantryProblem.NoSuchLocation => new NoSuchPantryLocation(),
            PantryProblem.NoSuchStock => new NoSuchPantryStock(),
            PantryProblem.FoodAlreadyStocked => new PantryFoodAlreadyStocked(),
            PantryProblem.OrderInvalid => new PantryOrderInvalid(),
            PantryProblem.EntriesInvalid => new PantryEntriesInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
}
