using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Pantry.PantryScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Pantry;

public class ReadingWhatRecipesNeedFromThePantry
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_stocked_household_reads_each_recipe_with_lines_and_the_lines_of_one()
    {
        var sam = await App.CreateHouseholdAsync();
        var supper = await App.CreateRecipeAsync(
            sam,
            "Leek rice",
            "1 cup rice",
            "2 leeks",
            "1 tsp salt"
        );
        await App.CreateRecipeAsync(
            sam,
            "Leek soup",
            "3 leeks",
            "1 leek",
            "1 carrot",
            "2 tbsp zorblax"
        );
        await App.CreateRecipeAsync(sam, "Water");
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(sam, shelf.Id, "rice");

        var all = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;
        var one = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, supper.Id, Today))
        ).Value;

        await Assert.That(all.Stocked).IsTrue();
        await Assert.That(all.Recipes.Count).IsEqualTo(2);
        var soup = all.Recipes.Single(r => r.Missing.Contains("Carrot"));
        await Assert
            .That(soup.Missing)
            .IsEquivalentTo(["Leek", "Carrot"], CollectionOrdering.Matching);
        await Assert.That(soup.Unrecognised).IsEqualTo(1);
        await Assert.That(one.Stocked).IsTrue();
        await Assert.That(one.Missing).IsEquivalentTo(["Leek"], CollectionOrdering.Matching);
        await Assert
            .That(one.Lines.Select(l => l.Fit))
            .IsEquivalentTo(
                [LineFit.OnHand, LineFit.ToBuy, LineFit.Staple],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task An_empty_pantry_is_not_stocked_and_reading_makes_none()
    {
        var sam = await App.CreateHouseholdAsync();
        var supper = await App.CreateRecipeAsync(sam, "Leek rice", "1 cup rice", "2 leeks");

        var all = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;
        var one = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, supper.Id, Today))
        ).Value;

        await Assert.That(all).IsEqualTo(PantryRecipeFits.NotStocked);
        await Assert.That(one).IsEqualTo(RecipePantryFit.NotStocked);
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_the_household_lacks_is_not_found_and_another_household_never_counts()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.CreateRecipeAsync(alex, "Leek rice", "1 cup rice", "2 leeks");
        var shelf = (await App.AddLocation(alex, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(alex, shelf.Id, "rice");
        var own = await App.CreateRecipeAsync(sam, "Rice bowl", "1 cup rice");
        var ownShelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(sam, ownShelf.Id, "carrot");

        var unknown = await App.Send<Result<RecipePantryFit>>(
            new GetRecipePantryFit(sam, Guid.NewGuid(), Today)
        );
        var notOurs = await App.Send<Result<RecipePantryFit>>(
            new GetRecipePantryFit(sam, theirs.Id, Today)
        );
        var ours = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;

        await Assert.That(unknown.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(notOurs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(ours.Recipes.Single().RecipeId).IsEqualTo(own.Id);
        await Assert.That(ours.Recipes.Single().Missing).IsEquivalentTo(["Rice"]);
    }

    [Test]
    public async Task Milk_and_a_lemon_stand_in_for_buttermilk_in_both_answers_until_an_eater_does_not_eat_milk()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await App.CreateRecipeAsync(sam, "Pancakes", "1 cup buttermilk", "1 leek");
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(sam, shelf.Id, "milk");
        await App.Stock(sam, shelf.Id, "lemon");

        var all = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;
        var one = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, recipe.Id, Today))
        ).Value;
        var robin = (await App.Send<Result<Eater>>(new AddEater(sam, "Robin", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("milk", FoodExclusionKind.Avoids)])
        );
        var allAfter = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;
        var oneAfter = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, recipe.Id, Today))
        ).Value;

        await Assert
            .That(all.Recipes.Single().Substituted)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
        await Assert.That(all.Recipes.Single().Missing).IsEquivalentTo(["Leek"]);
        await Assert
            .That(one.Substituted)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
        await Assert.That(one.Lines[0].Fit).IsEqualTo(LineFit.Substitute);
        await Assert
            .That(one.Lines[0].Substitute)
            .IsEqualTo(
                "Use the same amount of milk with 1 tbsp lemon juice per cup. Rest it 5 minutes."
            );
        await Assert.That(allAfter.Recipes.Single().Substituted).IsEmpty();
        await Assert
            .That(allAfter.Recipes.Single().Missing)
            .IsEquivalentTo(["Buttermilk", "Leek"], CollectionOrdering.Matching);
        await Assert.That(oneAfter.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert.That(oneAfter.Lines[0].Substitute).IsNull();
    }

    [Test]
    public async Task Trout_on_hand_is_named_as_similar_to_salmon_until_an_eater_does_not_eat_trout()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await App.CreateRecipeAsync(sam, "Poached salmon", "1 lb salmon");
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(sam, shelf.Id, "trout");

        var one = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, recipe.Id, Today))
        ).Value;
        var robin = (await App.Send<Result<Eater>>(new AddEater(sam, "Robin", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("trout", FoodExclusionKind.Allergy)])
        );
        var oneAfter = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, recipe.Id, Today))
        ).Value;

        await Assert.That(one.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert
            .That(one.Lines[0].Similar)
            .IsEquivalentTo(["Trout"], CollectionOrdering.Matching);
        await Assert.That(one.Missing).IsEquivalentTo(["Salmon"], CollectionOrdering.Matching);
        await Assert.That(oneAfter.Lines[0].Similar).IsEmpty();
    }

    [Test]
    public async Task A_date_set_in_the_pantry_says_in_both_answers_which_food_is_due_soon()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await App.CreateRecipeAsync(sam, "Pancakes", "1 cup yogurt", "1 leek");
        var fridge = (await App.AddLocation(sam, "Fridge")).Value.FindLocation("Fridge");
        var yogurt = (await App.Stock(sam, fridge.Id, "yogurt"))
            .Value.FindStock("Fridge", "yogurt")
            .Stock.Id;
        var friday = new DateOnly(2026, 12, 18);
        await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, yogurt, friday));

        var all = (
            await App.Send<Result<PantryRecipeFits>>(new ListRecipePantryFits(sam, Today))
        ).Value;
        var one = (
            await App.Send<Result<RecipePantryFit>>(new GetRecipePantryFit(sam, recipe.Id, Today))
        ).Value;
        var later = (
            await App.Send<Result<PantryRecipeFits>>(
                new ListRecipePantryFits(sam, friday.AddDays(1))
            )
        ).Value;

        await Assert
            .That(all.Recipes.Single().UseSoon)
            .IsEquivalentTo([new FoodDueSoon("Yogurt", friday)], CollectionOrdering.Matching);
        await Assert
            .That(one.UseSoon)
            .IsEquivalentTo([new FoodDueSoon("Yogurt", friday)], CollectionOrdering.Matching);
        await Assert.That(later.Recipes.Single().UseSoon).IsEmpty();
    }
}
