using KungFood.Domain.CookLog;
using KungFood.Domain.Foods;

namespace KungFood.Domain.Planning;

/// <summary>The whole points table a recipe is ranked by for a day. Integers only; the same facts always give the same total.</summary>
public static class WeekProposalScoring
{
    public const int Loved = 3;
    public const int Liked = 2;
    public const int Tolerated = 0;
    public const int Refused = -8;

    public const int NeverCooked = 2;
    public const int CookedWithin14Days = -6;
    public const int Cooked15To28DaysBefore = 0;
    public const int Cooked29To56DaysBefore = 2;
    public const int CookedOver56DaysBefore = 4;

    public const int PlannedLastWeek = -4;

    public const int NoTimeOnBudgetedNight = -2;

    public const int SameProteinOnFollowingDays = -4;
    public const int ProteinGroupInThirdMeal = -3;
    public const int SharedFreshFood = 1;
    public const int SharedFreshFoodsMaxPerPair = 3;

    public static readonly IReadOnlySet<FoodCategory> ProteinGroups = new HashSet<FoodCategory>
    {
        FoodCategory.Meat,
        FoodCategory.Poultry,
        FoodCategory.Seafood,
        FoodCategory.Legume,
        FoodCategory.Egg,
    };

    public static readonly IReadOnlySet<FoodCategory> FreshCategories = new HashSet<FoodCategory>
    {
        FoodCategory.Vegetable,
        FoodCategory.Herb,
        FoodCategory.Fruit,
        FoodCategory.Dairy,
    };

    public static int ForVerdict(Verdict verdict) =>
        verdict switch
        {
            Verdict.Loved => Loved,
            Verdict.Liked => Liked,
            Verdict.Tolerated => Tolerated,
            _ => Refused,
        };

    /// <summary>The points for the days between the last time it was cooked and <paramref name="day"/>; a recipe never cooked has none to count.</summary>
    public static int ForRecency(DateOnly? lastCooked, DateOnly day)
    {
        if (lastCooked is not { } cooked)
            return NeverCooked;
        var days = day.DayNumber - cooked.DayNumber;
        return days <= 14 ? CookedWithin14Days
            : days <= 28 ? Cooked15To28DaysBefore
            : days <= 56 ? Cooked29To56DaysBefore
            : CookedOver56DaysBefore;
    }

    /// <summary>
    /// The week points a meal on <paramref name="day"/> adds to the <paramref name="others"/> already in the week. Summed over every
    /// meal added in any order, they give the week's points.
    /// </summary>
    public static int ForJoining(IReadOnlyList<PlacedMeal> others, DateOnly day, MealProfile meal)
    {
        var points = 0;
        foreach (var other in others)
        {
            if (
                Math.Abs(other.Day.DayNumber - day.DayNumber) == 1
                && other.Profile.Groups.Overlaps(meal.Groups)
            )
                points += SameProteinOnFollowingDays;
            var shared = meal.Fresh.Keys.Count(other.Profile.Fresh.ContainsKey);
            points += SharedFreshFood * Math.Min(shared, SharedFreshFoodsMaxPerPair);
        }
        foreach (var group in meal.Groups)
            if (others.Count(o => o.Profile.Groups.Contains(group)) >= 2)
                points += ProteinGroupInThirdMeal;
        return points;
    }
}
