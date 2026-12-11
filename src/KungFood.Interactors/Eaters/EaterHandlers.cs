using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Households;
using KungFood.Domain.Eaters;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Eaters;

[WolverineHandler]
public static class EaterHandlers
{
    public static async Task<Result<IReadOnlyList<Eater>>> Handle(
        ListEaters query,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var catalogue = await foods.GetAsync(cancellationToken);
        return
            await RosterAsync(query.Caller.HouseholdId, households, eaters, cancellationToken)
                is { } roster
            ? Result.Ok<IReadOnlyList<Eater>>([.. roster.Select(e => e.Named(catalogue))])
            : Result.Fail<IReadOnlyList<Eater>>(new NoSuchHousehold());
    }

    public static async Task<Result<Eater>> Handle(
        GetEater query,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var catalogue = await foods.GetAsync(cancellationToken);
        return
            await RosterAsync(query.Caller.HouseholdId, households, eaters, cancellationToken)
                is { } roster
            && roster.FirstOrDefault(e => e.Id == query.EaterId) is { } eater
            ? Result.Ok(eater.Named(catalogue))
            : Result.Fail<Eater>(new NoSuchEater());
    }

    public static async Task<Result<Eater>> Handle(
        AddEater command,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var name = EaterRules.CleanName(command.Name);
        if (NameRefusal(name) is { } refusal)
            return Result.Fail<Eater>(refusal);

        var eater = new Eater(
            Guid.CreateVersion7(),
            name,
            null,
            EaterRules.CleanFlags(command.DietaryFlags)
        );
        await eaters.SaveAsync(command.Caller.HouseholdId, eater, cancellationToken);
        return Result.Ok(eater);
    }

    public static async Task<Result<Eater>> Handle(
        UpdateEater command,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await RosterAsync(householdId, households, eaters, cancellationToken) is not { } roster
            || roster.FirstOrDefault(e => e.Id == command.EaterId) is not { } current
        )
            return Result.Fail<Eater>(new NoSuchEater());

        var name = EaterRules.CleanName(command.Name);
        if (current.IsMember)
        {
            if (name != current.Name)
                return Result.Fail<Eater>(new EaterIsAMember());
        }
        else if (NameRefusal(name) is { } refusal)
        {
            return Result.Fail<Eater>(refusal);
        }

        var updated = current with
        {
            Name = name,
            DietaryFlags = EaterRules.CleanFlags(command.DietaryFlags),
        };
        await eaters.SaveAsync(householdId, updated, cancellationToken);
        return Result.Ok(updated.Named(await foods.GetAsync(cancellationToken)));
    }

    public static async Task<Result<Eater>> Handle(
        SetEaterFoods command,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await RosterAsync(householdId, households, eaters, cancellationToken) is not { } roster
            || roster.FirstOrDefault(e => e.Id == command.EaterId) is not { } current
        )
            return Result.Fail<Eater>(new NoSuchEater());

        var catalogue = await foods.GetAsync(cancellationToken);
        if (EaterFoodRules.FaultIn(command.Foods, catalogue) is { } fault)
            return Result.Fail<Eater>(new EaterFoodsInvalid(fault));

        var updated = (current with { FoodExclusions = [.. command.Foods] }).Named(catalogue);
        await eaters.SaveAsync(householdId, updated, cancellationToken);
        return Result.Ok(updated);
    }

    public static async Task<Result> Handle(
        RemoveEater command,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await RosterAsync(householdId, households, eaters, cancellationToken) is not { } roster
            || roster.FirstOrDefault(e => e.Id == command.EaterId) is not { } eater
        )
            return Result.Fail(new NoSuchEater());

        if (eater.IsMember)
            return Result.Fail(new EaterIsAMember());

        return await eaters.RemoveAsync(householdId, command.EaterId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchEater());
    }

    private static async Task<IReadOnlyList<Eater>?> RosterAsync(
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.Roster(household, await eaters.ListAsync(householdId, cancellationToken))
            : null;

    private static Error? NameRefusal(string name) =>
        name.Length switch
        {
            0 => new EaterNameMissing(),
            > EaterRules.NameMaxLength => new EaterNameTooLong(EaterRules.NameMaxLength),
            _ => null,
        };
}
