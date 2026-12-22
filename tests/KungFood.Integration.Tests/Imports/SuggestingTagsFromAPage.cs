using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Imports;

public class SuggestingTagsFromAPage
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Saving_keeps_the_tags_the_member_left_and_nothing_else()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml.BuildRecipePage(
                "Buttermilk Pancakes",
                ["1 1/2 cups flour, sifted", "2 eggs"],
                ["Whisk.", "Fry."],
                keywords: ["breakfast", "quick"],
                categories: ["Brunch"]
            )
        );
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
        await Assert
            .That(string.Join("|", import.Draft!.SuggestedTags))
            .IsEqualTo("breakfast|quick|Brunch");

        var saved = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pancakes",
                [],
                [],
                import.Id,
                Facts: new RecipeFactsInput(Tags: ["breakfast", "Brunch", "my own"])
            )
        );

        await Assert.That(string.Join("|", saved.Value.Tags)).IsEqualTo("breakfast|Brunch|my own");
    }
}
