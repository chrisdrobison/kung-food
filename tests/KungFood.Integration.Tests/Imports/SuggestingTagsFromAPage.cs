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
        var sam = await App.NewHouseholdAsync();
        var url = App.Pages.NewUrl();
        App.Pages.ServeHtml(
            url,
            RecipePageHtml.Of(
                "Buttermilk Pancakes",
                ["1 1/2 cups flour, sifted", "2 eggs"],
                ["Whisk.", "Fry."],
                keywords: ["breakfast", "quick"],
                categories: ["Brunch"]
            )
        );
        var started = await ImportFlows.StartedAsync(App, sam, url);
        var import = await ImportFlows.SettledAsync(App, sam, started.Id);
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
                Facts: new RecipeFactsDraft(Tags: ["breakfast", "Brunch", "my own"])
            )
        );

        await Assert.That(string.Join("|", saved.Value.Tags)).IsEqualTo("breakfast|Brunch|my own");
    }
}
