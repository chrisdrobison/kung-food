using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;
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
    public const int CustomTitleMaxLength = 100;

    public static readonly DateOnly EarliestMonday = new(1900, 1, 1);
    public static readonly DateOnly LatestMonday = new(2999, 12, 23);

    /// <summary>The Monday of the week the day is in.</summary>
    public static DateOnly GetMonday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static WeekPlan CreateEmptyPlan(DateOnly monday) => new(monday, []);

    /// <summary>The problem with a week's name, or null when it is a Monday in the range kept.</summary>
    public static WeekProblem? FindWeekProblem(DateOnly monday) =>
        monday.DayOfWeek != DayOfWeek.Monday ? WeekProblem.NotMonday
        : monday < EarliestMonday || monday > LatestMonday ? WeekProblem.OutOfRange
        : null;

    /// <summary>Whether <paramref name="day"/> is one of the seven days of the week that starts on <paramref name="monday"/>.</summary>
    public static bool IsInWeek(DateOnly monday, DateOnly day) =>
        day >= monday && day <= monday.AddDays(6);

    /// <summary>The note trimmed; null when nothing is left.</summary>
    public static string? CleanNote(string? typed) => TextKey.Clean(typed);

    /// <summary>What was typed for a custom meal, trimmed with inner white space collapsed; null when nothing is left.</summary>
    public static string? CleanCustomTitle(string? typed) => TextKey.Clean(typed);

    public static int CountMealsOn(WeekPlan plan, DateOnly day) =>
        plan.Meals.Count(m => m.Day == day);

    public static PlannedMeal? Find(WeekPlan plan, Guid mealId) =>
        plan.Meals.FirstOrDefault(m => m.Id == mealId);

    private static bool Follows(PlannedMeal later, PlannedMeal earlier) =>
        later.Day > earlier.Day || (later.Day == earlier.Day && later.Position > earlier.Position);

    /// <summary>Puts the meal at the end of its day.</summary>
    public static WeekPlan Add(WeekPlan plan, PlannedMeal meal) =>
        RenumberPositions(
            plan with
            {
                Meals = [.. plan.Meals, meal with { Position = int.MaxValue }],
            }
        );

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
        return RenumberPositions(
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

    /// <summary>
    /// The plan remembering that the week was put on the shopping list at <paramref name="at"/>, and the scale each meal of
    /// <paramref name="shoppedScales"/> went on at.
    /// </summary>
    public static WeekPlan MarkAddedToShopping(
        WeekPlan plan,
        DateTimeOffset at,
        IReadOnlyDictionary<Guid, Rational> shoppedScales
    ) =>
        plan with
        {
            AddedToShoppingAt = at,
            Meals =
            [
                .. plan.Meals.Select(m =>
                    shoppedScales.TryGetValue(m.Id, out var scale)
                        ? m with
                        {
                            ShoppedScale = scale,
                        }
                        : m
                ),
            ],
        };

    /// <summary>Takes the meal and any leftovers of it off the plan and closes the gaps; null when the plan has no such meal.</summary>
    public static WeekPlan? Remove(WeekPlan plan, Guid mealId) =>
        Find(plan, mealId) is null
            ? null
            : RenumberPositions(
                plan with
                {
                    Meals = [.. plan.Meals.Where(m => m.Id != mealId && m.LeftoversOf != mealId)],
                }
            );

    /// <summary>How many leftovers are of the meal, and so go with it when it is removed.</summary>
    public static int CountLeftovers(WeekPlan plan, Guid mealId) =>
        plan.Meals.Count(m => m.LeftoversOf == mealId);

    /// <summary>The recipe meal's scale replaced; null when the plan has no recipe meal with that id.</summary>
    public static WeekPlan? SetScale(WeekPlan plan, Guid mealId, Rational scale) =>
        Find(plan, mealId) is { Kind: PlannedMealKind.Recipe }
            ? plan with
            {
                Meals = [.. plan.Meals.Select(m => m.Id == mealId ? m with { Scale = scale } : m)],
            }
            : null;

    /// <summary>
    /// Why the meal cannot be skipped (<paramref name="skipping"/>) or have its skip undone, or null. <paramref name="today"/> is the caller's
    /// own date: a meal can be skipped on its day or after it, never before.
    /// </summary>
    public static SkipProblem? FindSkipProblem(PlannedMeal meal, bool skipping, DateOnly today) =>
        meal.Kind != PlannedMealKind.Recipe ? SkipProblem.NotRecipeMeal
        : skipping && meal.Day > today ? SkipProblem.Future
        : null;

    /// <summary>The recipe meal marked not cooked, as of <paramref name="at"/> unless it already was; null when the plan has no recipe meal with that id.</summary>
    public static WeekPlan? Skip(WeekPlan plan, Guid mealId, DateTimeOffset at) =>
        Find(plan, mealId) is { Kind: PlannedMealKind.Recipe }
            ? plan with
            {
                Meals =
                [
                    .. plan.Meals.Select(m =>
                        m.Id == mealId ? m with { SkippedAt = m.SkippedAt ?? at } : m
                    ),
                ],
            }
            : null;

    /// <summary>The meal no longer marked not cooked; null when the plan has no such meal.</summary>
    public static WeekPlan? Unskip(WeekPlan plan, Guid mealId) =>
        Find(plan, mealId) is null
            ? null
            : plan with
            {
                Meals =
                [
                    .. plan.Meals.Select(m => m.Id == mealId ? m with { SkippedAt = null } : m),
                ],
            };

    /// <summary>
    /// The first thing wrong with the plan's leftovers, or null when all are right: each that names a meal is of a recipe meal of
    /// the plan and follows it, on a later day or later in the same day.
    /// </summary>
    public static LeftoversProblem? FindLeftoversProblem(WeekPlan plan) =>
        plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Leftovers)
            .Select(m => FindLeftoversProblem(plan, m))
            .FirstOrDefault(problem => problem is not null);

    /// <summary>What is wrong with one leftovers meal of the plan, or null when nothing is.</summary>
    public static LeftoversProblem? FindLeftoversProblem(WeekPlan plan, PlannedMeal leftovers)
    {
        if (leftovers.LeftoversOf is not { } sourceId)
            return null;
        if (Find(plan, sourceId) is not { } source)
            return LeftoversProblem.SourceMissing;
        if (source.Kind != PlannedMealKind.Recipe)
            return LeftoversProblem.SourceNotRecipe;
        return Follows(leftovers, source) ? null : LeftoversProblem.BeforeSource;
    }

    /// <summary>
    /// Builds the plan as it is read. A recipe not in <paramref name="listings"/> is gone, and planned eaters not in <paramref
    /// name="roster"/> are left out.
    /// </summary>
    public static WeekPlanView BuildView(
        WeekPlan plan,
        IReadOnlyList<Eater> roster,
        IReadOnlyDictionary<Guid, RecipeListing> listings,
        IReadOnlyDictionary<Guid, CookLogEntry> answers,
        IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> foods
    ) =>
        new(
            plan.Monday,
            roster,
            [
                .. plan.Meals.Select(meal =>
                {
                    var eating = roster.Select(e => e.Id).Where(meal.EaterIds.Contains).ToList();
                    var source =
                        meal.Kind != PlannedMealKind.Leftovers ? meal
                        : meal.LeftoversOf is { } of ? Find(plan, of)
                        : null;
                    var recipeId = source?.Kind == PlannedMealKind.Recipe ? source.RecipeId : null;
                    var listing = recipeId is { } id ? listings.GetValueOrDefault(id) : null;
                    var gone = recipeId is not null && listing is null;
                    var entry =
                        meal.Kind == PlannedMealKind.Recipe
                            ? answers.GetValueOrDefault(meal.Id)
                            : null;
                    var title =
                        meal.Kind == PlannedMealKind.Custom ? meal.CustomTitle
                        : recipeId is null ? null
                        : listing?.Title ?? source!.RecipeTitle;
                    return new PlannedMealView(
                        meal,
                        title,
                        gone,
                        eating,
                        eating.Count == roster.Count,
                        recipeId is { } cooking && !gone
                            ? FoodConflicts.FindConflicts(
                                foods.GetValueOrDefault(cooking) ?? [],
                                [.. roster.Where(e => eating.Contains(e.Id))]
                            )
                            : [],
                        recipeId,
                        meal.Kind == PlannedMealKind.Leftovers ? source?.Day : null,
                        [
                            .. plan
                                .Meals.Where(m => m.LeftoversOf == meal.Id)
                                .OrderBy(m => m.Day)
                                .ThenBy(m => m.Position)
                                .Select(m => m.Id),
                        ],
                        entry is not null ? PlannedOutcome.Cooked
                            : meal is { Kind: PlannedMealKind.Recipe, SkippedAt: not null }
                                ? PlannedOutcome.Skipped
                            : PlannedOutcome.None,
                        entry is null
                            ? null
                            : entry with
                            {
                                Verdicts =
                                [
                                    .. entry
                                        .Verdicts.OrderBy(
                                            v => v.EaterName,
                                            StringComparer.InvariantCultureIgnoreCase
                                        )
                                        .ThenBy(v => v.EaterId),
                                ],
                            },
                        listing?.Photo,
                        meal.Kind == PlannedMealKind.Recipe ? listing?.ShownMinutes : null
                    );
                }),
            ],
            plan.AddedToShoppingAt
        );

    /// <summary>Sorts meals by day then position and renumbers each day from 0.</summary>
    private static WeekPlan RenumberPositions(WeekPlan plan) =>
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
