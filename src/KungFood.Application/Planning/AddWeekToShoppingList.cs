using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Puts the recipes of the named meals of the week that starts on <paramref name="Monday"/> on the shopping list in one change. A recipe
/// planned more than once goes on at the sum of its meals' scales and replaces any earlier share of it. Eating-out meals and meals whose
/// recipe is gone are skipped. With <paramref name="LeaveOutPantry"/> the lines the pantry covers stay off the list.
/// </summary>
public sealed record AddWeekToShoppingList(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<Guid> MealIds,
    bool LeaveOutPantry = false
) : IHouseholdScoped;
