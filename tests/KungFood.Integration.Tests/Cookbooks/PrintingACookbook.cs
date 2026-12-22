using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Cookbooks;

public class PrintingACookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_cookbook_prints_the_recipes_in_no_section_then_each_section_in_order_with_the_latest_version_of_each()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights", "Quick and kind.");
        var (a, b, c) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili")
        );
        foreach (var recipe in new[] { a, b, c })
            await App.Add(sam, cookbook, recipe);
        var desserts = await App.MakeSection(sam, cookbook, "Desserts");
        await App.SetCookbookOrderAsync(sam, cookbook, [a.Id], (desserts, [b.Id, c.Id]));
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam,
                b.Id,
                b.Version,
                "Beans on toast",
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("2 slices bread", null, null, null, null, null)]
                    ),
                ],
                [new StepGroupInput(null, [new StepInput("Toast it.")])],
                new RecipeFactsInput(Notes: ["Best warm."])
            )
        );

        var printed = (
            await App.Send<Result<PrintableCookbook>>(new GetPrintableCookbook(sam, cookbook.Id))
        ).Value;

        await Assert.That(printed.Cookbook.Name).IsEqualTo("Weeknights");
        await Assert.That(printed.Cookbook.Description).IsEqualTo("Quick and kind.");
        await Assert.That(printed.Cookbook.Sections.Single().Name).IsEqualTo("Desserts");
        await Assert
            .That(string.Join(", ", printed.Recipes.Select(r => r.Title)))
            .IsEqualTo("Ants, Beans on toast, Chili");
        var beans = printed.Recipes[1];
        await Assert.That(beans.Version).IsEqualTo(2);
        await Assert
            .That(beans.IngredientGroups.Single().Lines.Single().Text)
            .IsEqualTo("2 slices bread");
        await Assert.That(beans.StepGroups.Single().Steps.Single().Text).IsEqualTo("Toast it.");
        await Assert.That(beans.Notes).IsEquivalentTo(["Best warm."]);
    }

    [Test]
    public async Task A_cookbook_of_another_household_and_one_shared_with_this_household_are_refused_as_no_such_cookbook()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.MakeCookbook(alex, "Alex's");
        var shared = await App.ShareCookbookAsync(alex, sam, "Shared with Sam", "Rice");

        var apart = await App.Send<Result<PrintableCookbook>>(
            new GetPrintableCookbook(sam, theirs.Id)
        );
        var read = await App.Send<Result<PrintableCookbook>>(
            new GetPrintableCookbook(sam, shared.Id)
        );

        await Assert.That(apart.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(read.HasError<NoSuchCookbook>()).IsTrue();
    }
}
