using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Plans the weeks that have no meals, and records the planned meals already cooked.</summary>
public static class WeekFiller
{
    public static async Task FillWeeksAsync(Account account, DateOnly today, Tally tally)
    {
        var eaters = await EaterFiller.ReadEaterIdsAsync(account);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        foreach (var week in account.Data.Weeks ?? [])
        {
            var start = monday.AddDays(7 * week.WeekOffset);
            var path = account.BuildPath($"week-plans/{start:yyyy-MM-dd}");
            var item = $"Week of {start:yyyy-MM-dd}";
            var plan = await account.Api.GetAsync<WeekPlanDetail>(path, item);
            if (plan.Meals.Count > 0)
            {
                foreach (var _ in week.Meals)
                    tally.CountKept();
                continue;
            }

            var sources = new Dictionary<DayOfWeek, Guid>();
            foreach (
                var meal in week
                    .Meals.OrderBy(m => m.Kind == PlannedMealType.Leftovers)
                    .ThenBy(m => FindDate(start, m.Day))
            )
            {
                var before = plan.Meals.Select(m => m.Id).ToHashSet();
                var day = FindDate(start, meal.Day);
                plan = await account.Api.PostAsync<WeekPlanDetail>(
                    $"{path}/meals",
                    BuildMeal(account, meal, day, sources, item),
                    $"{item}, {meal.Day}"
                );
                var added = plan.Meals.Single(m => !before.Contains(m.Id)).Id;
                tally.CountAdded();

                if (meal.Kind == PlannedMealType.Recipe)
                    sources.TryAdd(meal.Day, added);
                if (meal.Cooked is { } cooked && day <= today)
                    await RecordCookedAsync(
                        account,
                        meal,
                        new NewCookLogEntry(
                            day,
                            null,
                            cooked.Note,
                            CookLogFiller.BuildVerdicts(cooked.Verdicts, eaters, item),
                            new CookLogPlannedMeal(start, added)
                        )
                    );
            }
        }
    }

    private static DateOnly FindDate(DateOnly monday, DayOfWeek day) =>
        monday.AddDays(((int)day + 6) % 7);

    private static NewPlannedMeal BuildMeal(
        Account account,
        MealData meal,
        DateOnly day,
        Dictionary<DayOfWeek, Guid> sources,
        string item
    )
    {
        Guid? leftoversOf = null;
        if (meal.LeftoversOf is { } source)
            leftoversOf = sources.TryGetValue(source, out var id)
                ? id
                : throw new SampleDataException($"{item}: no recipe is planned on {source}.");

        return new NewPlannedMeal(
            day,
            meal.Kind,
            RecipeId: meal.Recipe is { } key ? account.FindRecipeId(key) : null,
            Note: meal.Note,
            LeftoversOf: leftoversOf
        );
    }

    private static Task RecordCookedAsync(Account account, MealData meal, NewCookLogEntry entry)
    {
        var key = meal.Recipe
            ?? throw new SampleDataException($"Only a recipe meal can be cooked ({meal.Day}).");
        return account.Api.PostAsync(
            account.BuildPath($"recipes/{account.FindRecipeId(key)}/cook-log"),
            entry,
            $"Cooked {key} on {entry.CookedOn:yyyy-MM-dd}"
        );
    }
}
