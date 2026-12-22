using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class SuggestingMealsWithoutExcludedFoods
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task SetEaterFoodsAsync(Caller who, Guid eaterId, params EaterFoodExclusion[] foods) =>
        App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, foods));

    private async Task<WeekProposal> ProposeSuccessfullyAsync(Caller who, params Guid[] without) =>
        (
            await App.Send<Result<WeekProposal>>(
                new ProposeWeek(who, Week, [GetDay(1)], GetDay(0), without)
            )
        ).Value;

    private static string[] GetTitles(WeekProposal proposal) =>
        [
            .. proposal
                .Days.SelectMany(d => (d.Pick is null ? [] : new[] { d.Pick }).Concat(d.Alternates))
                .Select(r => r.Title),
        ];

    [Test]
    public async Task A_recipe_with_a_food_any_eater_does_not_eat_is_left_out_and_counted_once()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.CreateRecipeAsync(sam, "Apple crumble", "2 apples");
        await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts", "1 lb mushrooms");
        await App.CreateRecipeAsync(sam, "Scallion pancakes", "4 scallions");
        await App.CreateRecipeAsync(sam, "Mushroom soup", "1 lb mushrooms");
        await SetEaterFoodsAsync(
            sam,
            sam.AccountId,
            CreateAllergy("peanut"),
            CreateAvoidedFood("mushroom")
        );
        await SetEaterFoodsAsync(sam, robin.Id, CreateAvoidedFood("green-onion"));

        var proposal = await ProposeSuccessfullyAsync(sam);

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(3);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_to_leave_out_is_not_counted_as_left_out()
    {
        var sam = await App.CreateHouseholdAsync();
        var planned = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        var skipped = await App.CreateRecipeAsync(sam, "Peanut slaw", "1/2 cup peanuts");
        await App.CreateRecipeAsync(sam, "Noodles", "1/2 cup peanuts");
        await App.CreateRecipeAsync(sam, "Apple crumble", "2 apples");
        await SetEaterFoodsAsync(sam, sam.AccountId, CreateAllergy("peanut"));
        await App.Plan(sam, planned, GetDay(3));

        var proposal = await ProposeSuccessfullyAsync(sam, skipped.Id);

        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task A_removed_eater_and_another_households_list_leave_no_recipe_out()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        await SetEaterFoodsAsync(sam, robin.Id, CreateAllergy("peanut"));
        await SetEaterFoodsAsync(alex, alex.AccountId, CreateAllergy("peanut"));
        await App.Send<Result>(new RemoveEater(sam, robin.Id));

        var proposal = await ProposeSuccessfullyAsync(sam);

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task When_every_recipe_is_left_out_the_day_has_no_pick()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        await SetEaterFoodsAsync(sam, sam.AccountId, CreateAllergy("peanut"));

        var proposal = await ProposeSuccessfullyAsync(sam);

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_that_links_to_a_recipe_with_an_excluded_food_is_left_out_and_counted()
    {
        var sam = await App.CreateHouseholdAsync();
        var sauce = await App.CreateRecipeAsync(sam, "Peanut sauce", "1/2 cup peanuts");
        await App.CreateLinkingRecipeAsync(sam, "Satay", "1 cup dipping sauce", sauce);
        await App.CreateRecipeAsync(sam, "Apple crumble", "2 apples");
        await SetEaterFoodsAsync(sam, sam.AccountId, CreateAllergy("peanut"));

        var proposal = await ProposeSuccessfullyAsync(sam);

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(2);
    }
}
