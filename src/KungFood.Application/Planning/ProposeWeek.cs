using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Proposes a recipe, with alternates, for each of <paramref name="Days"/> of the week that starts on <paramref name="Monday"/>, from
/// <paramref name="Today"/> (the caller's own date) on; when null, for every day of the week from today on that has no meal.
/// Recipes in <paramref name="Without"/> are left out. Nothing is changed.
/// </summary>
public sealed record ProposeWeek(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<DateOnly>? Days,
    DateOnly Today,
    IReadOnlyList<Guid> Without
) : IHouseholdScoped;
