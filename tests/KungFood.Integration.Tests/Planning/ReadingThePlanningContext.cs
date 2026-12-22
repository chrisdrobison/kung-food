using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Pantry;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Pantry.PantryScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

/// <summary>The planning context gathered from the household's stored data.</summary>
public class ReadingThePlanningContext
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<PlanningContext> GetPlanningContextAsync(Caller who) =>
        (
            await App.Send<Result<PlanningContext>>(new GetPlanningContext(who, Week, GetDay(2)))
        ).Value;

    private async Task StockWithUseBy(Caller who, string food, DateOnly? useBy)
    {
        var pantry = await App.GetPantryAsync(who);
        var place = pantry.Locations.FirstOrDefault(l => l.Name == "Fridge")
            ?? (await App.AddLocation(who, "Fridge")).Value.FindLocation("Fridge");
        var stocked = await App.Stock(who, place.Id, food);
        if (useBy is { } day)
            await App.Send<Result<PantryView>>(
                new SetPantryStockUseBy(who, stocked.Value.FindStock("Fridge", food).Stock.Id, day)
            );
    }

    [Test]
    public async Task The_context_holds_the_eaters_foods_cook_log_verdicts_pantry_and_open_days_of_the_week()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam,
                robin.Id,
                [
                    new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy),
                    new EaterFoodExclusion("mushroom", FoodExclusionKind.Avoids),
                ]
            )
        );
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        await App.CreateRecipeAsync(sam, "Never cooked");
        await App.RecordSuccessfullyAsync(
            sam,
            dal,
            CreateCookLogDraft(
                Today.AddDays(-6),
                verdicts: [CreateVerdictDraft(sam.AccountId, Verdict.Loved)]
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            dal,
            CreateCookLogDraft(Today, verdicts: [CreateVerdictDraft(robin.Id, Verdict.Refused)])
        );
        await StockWithUseBy(sam, "spinach", GetDay(3));
        await StockWithUseBy(sam, "rice", null);
        await App.Plan(sam, await App.CreateRecipeAsync(sam, "Stew"), GetDay(3));

        var context = await GetPlanningContextAsync(sam);

        var eater = context.Eaters.Single(e => e.Id == robin.Id);
        await Assert.That(eater.IsMember).IsFalse();
        await Assert
            .That(eater.FoodExclusions.Select(f => (f.FoodName, f.Kind)))
            .IsEquivalentTo([
                ("Peanut", FoodExclusionKind.Allergy),
                ("Mushroom", FoodExclusionKind.Avoids),
            ]);
        await Assert.That(context.Eaters.Single(e => e.Id == sam.AccountId).IsMember).IsTrue();
        var cooked = context.Recipes.Single();
        await Assert.That(cooked.Title).IsEqualTo("Dal");
        await Assert.That(cooked.LastCookedOn).IsEqualTo(Today);
        await Assert
            .That(cooked.Verdicts.Select(v => (v.EaterId, v.Verdict)))
            .IsEquivalentTo([(sam.AccountId, Verdict.Loved), (robin.Id, Verdict.Refused)]);
        await Assert
            .That(context.Pantry.Select(f => (f.Name, f.UseBy)))
            .IsEquivalentTo(
                [("Spinach", (DateOnly?)GetDay(3)), ("Rice", null)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(context.OpenDays)
            .IsEquivalentTo([GetDay(2), GetDay(4), GetDay(5), GetDay(6)]);
    }

    [Test]
    public async Task Another_households_eaters_cook_log_pantry_and_meals_are_not_in_it()
    {
        var (sam, other) = await App.CreateTwoHouseholdsAsync();
        var stranger = await App.AddEaterAsync(other, "Stranger");
        var secret = await App.CreateRecipeAsync(other, "Secret stew");
        await App.RecordSuccessfullyAsync(
            other,
            secret,
            CreateCookLogDraft(Today, verdicts: [CreateVerdictDraft(stranger.Id, Verdict.Loved)])
        );
        await StockWithUseBy(other, "salmon", GetDay(3));
        await App.Plan(other, secret, GetDay(4));

        var context = await GetPlanningContextAsync(sam);

        await Assert.That(context.Eaters.Select(e => e.Id)).DoesNotContain(stranger.Id);
        await Assert.That(context.Recipes).IsEmpty();
        await Assert.That(context.Pantry).IsEmpty();
        await Assert.That(context.OpenDays.Count).IsEqualTo(5);
    }
}
