using KungFood.Integration.Tests.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Export;

public class DownloadingAnAssistantsRecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task The_recipe_file_names_the_token_and_the_kind_and_has_no_import_id()
    {
        var sam = await App.CreateHouseholdAsync();
        await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var archive = await ExportScenes.Download(App, sam);

        var file = archive.Paths.Single(p => p.StartsWith("recipes/"));
        var provenance = archive.ReadJson(file).GetProperty("kungFood").GetProperty("provenance");
        await Assert.That(provenance.GetProperty("kind").GetString()).IsEqualTo("Assistant");
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("AssistantSaved");
        await Assert
            .That(provenance.GetProperty("assistantTokenName").GetString())
            .IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.TryGetProperty("importId", out _)).IsFalse();
    }
}
