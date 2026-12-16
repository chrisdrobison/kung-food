using KungFood.Domain.CookLog;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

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

    public const int PreferencePoints = 100;
    public const int UseFoodPoints = 3;

    public const int SomePantryPointsPerThingToBuy = -1;
    public const int SomePantryThingsToBuyMax = 6;
    public const int MostPantryPointsPerThingToBuy = -3;
    public const int MostPantryThingsToBuyMax = 8;

    public const int SomeUseUpPointsPerFood = 6;
    public const int MostUseUpPointsPerFood = 20;
    public const int UseUpFoodsMax = 3;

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

    /// <summary>
    /// The points a meal on <paramref name="day"/> earns for the nights and day preferences, against the <paramref name="others"/> already in
    /// the week: <see cref="PreferencePoints"/> for each meal of the kind up to the minimum and minus that for each beyond the maximum, and
    /// that for the pick of a day that asked for its kind. Summed over every meal added in any order they give 100 times the shortfall or
    /// excess, up to a constant.
    /// </summary>
    public static int ForPreferences(
        IReadOnlyList<PlacedMeal> others,
        DateOnly day,
        MealProfile meal,
        IReadOnlyList<WeekPreference> preferences
    )
    {
        var points = 0;
        foreach (var p in preferences)
        {
            if (p.Meal is not { } kind || !kind.Matches(meal))
                continue;
            if (p.Kind == PreferenceKind.Day)
            {
                if (p.Day == day)
                    points += PreferencePoints;
            }
            else if (p.Kind == PreferenceKind.Nights)
            {
                var placed = others.Count(o => kind.Matches(o.Profile));
                if (placed < p.Min)
                    points += PreferencePoints;
                if (p.Max is { } max && placed >= max)
                    points -= PreferencePoints;
            }
        }
        return points;
    }

    /// <summary>The night points of a recipe for the foods asked for: <see cref="UseFoodPoints"/> once, however many of them it uses.</summary>
    public static int ForUsingFoods(MealProfile meal, IReadOnlyList<WeekPreference> preferences) =>
        preferences.Any(p => p.Kind == PreferenceKind.UseFood && meal.Foods.Contains(p.FoodId!))
            ? UseFoodPoints
            : 0;

    /// <summary>The night points of a recipe for what it needs from the store, by how much the proposal leans on the pantry.</summary>
    public static int ForPantry(PantryFirst setting, PantryFit fit) =>
        setting switch
        {
            PantryFirst.Some => SomePantryPointsPerThingToBuy
                * Math.Min(fit.Buying, SomePantryThingsToBuyMax),
            PantryFirst.Most => MostPantryPointsPerThingToBuy
                * Math.Min(fit.Buying, MostPantryThingsToBuyMax),
            _ => 0,
        };

    /// <summary>The week points for each food to use up, by how much the proposal leans on the pantry.</summary>
    public static int UseUpPoints(PantryFirst setting) =>
        setting switch
        {
            PantryFirst.Some => SomeUseUpPointsPerFood,
            PantryFirst.Most => MostUseUpPointsPerFood,
            _ => 0,
        };

    /// <summary>
    /// The foods to use up that a meal on <paramref name="day"/> uses in time and that no meal among the <paramref name="others"/>
    /// already uses in time: a use is in time on a day up to the food's date.
    /// </summary>
    public static IReadOnlyList<FoodToUseUp> UsedUp(
        IReadOnlyList<PlacedMeal> others,
        DateOnly day,
        MealProfile meal,
        IReadOnlyList<FoodToUseUp> toUseUp
    ) =>
        [
            .. toUseUp.Where(f =>
                day <= f.Date
                && meal.Foods.Contains(f.FoodId)
                && !others.Any(o => o.Day <= f.Date && o.Profile.Foods.Contains(f.FoodId))
            ),
        ];

    /// <summary>The week points a meal on <paramref name="day"/> adds, against the <paramref name="others"/> already in the week, for using up food in time.</summary>
    public static int ForUsingUp(
        IReadOnlyList<PlacedMeal> others,
        DateOnly day,
        MealProfile meal,
        WeekUseUp useUp
    ) =>
        useUp.Foods.Count == 0
            ? 0
            : useUp.PointsEach
                * Math.Min(UsedUp(others, day, meal, useUp.Foods).Count, UseUpFoodsMax);
}
