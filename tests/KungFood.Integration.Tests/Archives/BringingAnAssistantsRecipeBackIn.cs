using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

public class BringingAnAssistantsRecipeBackIn
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_recipe_an_assistant_wrote_keeps_its_token_name_and_source_through_the_household_archive_and_gets_no_import()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Today);
        var made = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, sourceUrl: "https://cooks.example/stew")
        );
        var archive = await App.Download(sam);

        var restore = await App.BringInArchiveAsync(lee, ArchiveFiles.Zip(archive));

        await Assert.That(restore.Summary!.Added).IsEqualTo(1);
        var listing = (await App.ListRecipesAsync(lee)).Single();
        var provenance = (await App.Read(lee, listing.Id)).Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.AssistantSaved);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Assistant);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.AssistantTokenId).IsNull();
        await Assert.That(provenance.ImportId).IsNull();
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
        await Assert
            .That(provenance.ImportedAt)
            .IsEqualTo(made.Recipe.Recipe.Provenance!.ImportedAt);
    }
}
