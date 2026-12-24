using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Puts the recipes of the named meals of a week on the shopping list, at the sum of the scales of repeats. Meals with no recipe are
/// skipped.
/// </summary>
/// <param name="Monday">The week's Monday.</param>
/// <param name="LeaveOutPantry">Whether the lines the pantry covers stay off the list.</param>
/// <param name="LeftOut">Ids of ingredient lines not to add.</param>
public sealed record AddWeekToShoppingList(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<Guid> MealIds,
    bool LeaveOutPantry = false,
    IReadOnlyList<Guid>? LeftOut = null
) : IHouseholdScoped;
