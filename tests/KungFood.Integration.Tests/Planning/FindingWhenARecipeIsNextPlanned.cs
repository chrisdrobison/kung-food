using FluentResults;
using KungFood.Application.Planning;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class FindingWhenARecipeIsNextPlanned
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_recipe_is_next_planned_on_the_first_day_on_or_after_the_date_asked_across_weeks()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        await App.Plan(sam, chili, GetDay(1));
        await App.Plan(sam, chili, NextWeek.AddDays(1), week: NextWeek);
        await App.Plan(sam, soup, GetDay(2));

        var onTheDay = await App.Send<Result<DateOnly?>>(
            new GetNextPlannedDay(sam, chili.Id, GetDay(1))
        );
        var afterIt = await App.Send<Result<DateOnly?>>(
            new GetNextPlannedDay(sam, chili.Id, GetDay(2))
        );
        var past = await App.Send<Result<DateOnly?>>(
            new GetNextPlannedDay(sam, chili.Id, NextWeek.AddDays(2))
        );

        await Assert.That(onTheDay.Value).IsEqualTo(GetDay(1));
        await Assert.That(afterIt.Value).IsEqualTo(NextWeek.AddDays(1));
        await Assert.That(past.IsSuccess).IsTrue();
        await Assert.That(past.Value).IsNull();
    }

    [Test]
    public async Task A_recipe_never_planned_answers_none_and_eating_out_and_other_recipes_do_not_count()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        await App.Plan(sam, soup, GetDay(1));
        await App.PlanEatingOut(sam, GetDay(2));

        var next = await App.Send<Result<DateOnly?>>(new GetNextPlannedDay(sam, chili.Id, Week));

        await Assert.That(next.IsSuccess).IsTrue();
        await Assert.That(next.Value).IsNull();
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var next = await App.Send<Result<DateOnly?>>(
            new GetNextPlannedDay(sam, Guid.NewGuid(), Week)
        );

        await Assert.That(next.IsFailed).IsTrue();
    }
}
