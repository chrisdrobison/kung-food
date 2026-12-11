using KungFood.Domain.Eaters;
using KungFood.Domain.Text;
using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a week plan may hold and how it changes. A week starts on Monday and is named by that date; every rule works on calendar dates.
/// A change never leaves a gap in a day's positions.
/// </summary>
public static class WeekPlanRules
{
    public const int MaxMealsPerDay = 12;
    public const int NoteMaxLength = 200;

    public static readonly DateOnly EarliestMonday = new(1900, 1, 1);
    public static readonly DateOnly LatestMonday = new(2999, 12, 27);

    public static WeekPlan Empty(DateOnly monday) => new(monday, []);

    /// <summary>The problem with a week's name, or null when it is a Monday in the range kept.</summary>
    public static WeekProblem? ProblemWithWeek(DateOnly monday) =>
        monday.DayOfWeek != DayOfWeek.Monday ? WeekProblem.NotMonday
        : monday < EarliestMonday || monday > LatestMonday ? WeekProblem.OutOfRange
        : null;

    /// <summary>Whether <paramref name="day"/> is one of the seven days of the week that starts on <paramref name="monday"/>.</summary>
    public static bool IsInWeek(DateOnly monday, DateOnly day) =>
        day >= monday && day <= monday.AddDays(6);

    /// <summary>The note trimmed; null when nothing is left.</summary>
    public static string? CleanNote(string? typed) => TextKey.Clean(typed);

    public static int CountOn(WeekPlan plan, DateOnly day) => plan.Meals.Count(m => m.Day == day);

    public static PlannedMeal? Find(WeekPlan plan, Guid mealId) =>
        plan.Meals.FirstOrDefault(m => m.Id == mealId);

    /// <summary>Puts the meal at the end of its day.</summary>
    public static WeekPlan Add(WeekPlan plan, PlannedMeal meal) =>
        Tidy(plan with { Meals = [.. plan.Meals, meal with { Position = int.MaxValue }] });

    /// <summary>Replaces the scale, eaters and note of a meal; null when the plan has no such meal.</summary>
    public static WeekPlan? Change(
        WeekPlan plan,
        Guid mealId,
        Rational scale,
        IReadOnlyList<Guid> eaterIds,
        string? note
    ) =>
        Find(plan, mealId) is null
            ? null
            : plan with
            {
                Meals =
                [
                    .. plan.Meals.Select(m =>
                        m.Id == mealId
                            ? m with
                            {
                                Scale = m.Kind == PlannedMealKind.Recipe ? scale : Rational.One,
                                EaterIds = eaterIds,
                                Note = note,
                            }
                            : m
                    ),
                ],
            };

    /// <summary>
    /// Puts the meal on <paramref name="day"/> so that it is the one at <paramref name="position"/> there, counting the day without it;
    /// a position past the end puts it last. Null when the plan has no such meal.
    /// </summary>
    public static WeekPlan? Place(WeekPlan plan, Guid mealId, DateOnly day, int position)
    {
        if (Find(plan, mealId) is not { } meal)
            return null;

        var others = plan.Meals.Where(m => m.Id != mealId).ToList();
        var target = others.Where(m => m.Day == day).OrderBy(m => m.Position).ToList();
        target.Insert(Math.Clamp(position, 0, target.Count), meal with { Day = day });
        return Tidy(
            plan with
            {
                Meals =
                [
                    .. others.Where(m => m.Day != day),
                    .. target.Select((m, at) => m with { Position = at }),
                ],
            }
        );
    }

    /// <summary>The plan remembering that the week was put on the shopping list at <paramref name="at"/>.</summary>
    public static WeekPlan AddedToShopping(WeekPlan plan, DateTimeOffset at) =>
        plan with
        {
            AddedToShoppingAt = at,
        };

    /// <summary>Takes the meal off the plan and closes the gap; null when the plan has no such meal.</summary>
    public static WeekPlan? Remove(WeekPlan plan, Guid mealId) =>
        Find(plan, mealId) is null
            ? null
            : Tidy(plan with { Meals = [.. plan.Meals.Where(m => m.Id != mealId)] });

    /// <summary>
    /// The plan as it is read. A recipe not in <paramref name="titles"/> is gone. Planned eaters who are no longer in
    /// <paramref name="roster"/> are left out.
    /// </summary>
    public static WeekPlanView View(
        WeekPlan plan,
        IReadOnlyList<Eater> roster,
        IReadOnlyDictionary<Guid, string> titles
    ) =>
        new(
            plan.Monday,
            roster,
            [
                .. plan.Meals.Select(meal =>
                {
                    var eating = roster.Select(e => e.Id).Where(meal.EaterIds.Contains).ToList();
                    var gone =
                        meal.Kind == PlannedMealKind.Recipe
                        && !(meal.RecipeId is { } id && titles.ContainsKey(id));
                    var title =
                        meal.Kind != PlannedMealKind.Recipe ? null
                        : meal.RecipeId is { } known && titles.TryGetValue(known, out var current)
                            ? current
                        : meal.RecipeTitle;
                    return new PlannedMealView(
                        meal,
                        title,
                        gone,
                        eating,
                        eating.Count == roster.Count
                    );
                }),
            ],
            plan.AddedToShoppingAt
        );

    // By day, then position, with the positions of each day renumbered from 0.
    private static WeekPlan Tidy(WeekPlan plan) =>
        plan with
        {
            Meals =
            [
                .. plan
                    .Meals.GroupBy(m => m.Day)
                    .OrderBy(g => g.Key)
                    .SelectMany(g =>
                        g.OrderBy(m => m.Position).Select((m, at) => m with { Position = at })
                    ),
            ],
        };
}
