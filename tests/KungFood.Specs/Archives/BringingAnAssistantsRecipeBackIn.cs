using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Recipes;
using KungFood.Testing;

namespace KungFood.Specs.Archives;

public class BringingAnAssistantsRecipeBackIn
{
    [Test]
    public async Task A_recipe_an_assistant_wrote_keeps_its_token_name_and_source_through_the_household_archive_and_gets_no_import()
    {
        var (system, sam, lee) = await BringingIn.StartAsync();
        await using var _ = system;
        var made = await AssistantRecipes.Save(
            system,
            AssistantRecipes.Make(sam.Caller, sourceUrl: "https://cooks.example/stew")
        );
        var archive = await BringingIn.Download(system, sam);

        var restore = await BringingIn.Run(system, lee, ArchiveFiles.Zip(archive));

        await Assert.That(restore.Summary!.Added).IsEqualTo(1);
        var listing = (await BringingIn.RecipesOf(system, lee)).Single();
        var back = (await system.Send<Result<Recipe>>(new GetRecipe(lee.Caller, listing.Id))).Value;
        var provenance = back.Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.AssistantSaved);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Assistant);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.AssistantTokenId).IsNull();
        await Assert.That(provenance.ImportId).IsNull();
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
        await Assert
            .That(provenance.ImportedAt)
            .IsEqualTo(made.Recipe.Recipe.Provenance!.ImportedAt);
    }

    [Test]
    public async Task The_recipe_file_names_the_token_and_the_kind_and_has_no_import_id()
    {
        var started = await BringingIn.StartAsync();
        await using var system = started.System;
        var sam = started.Sam;
        await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var archive = await BringingIn.Download(system, sam);

        var file = archive.Paths.Single(p => p.StartsWith("recipes/"));
        var provenance = archive.Json(file).GetProperty("kungFood").GetProperty("provenance");
        await Assert.That(provenance.GetProperty("kind").GetString()).IsEqualTo("Assistant");
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("AssistantSaved");
        await Assert
            .That(provenance.GetProperty("assistantTokenName").GetString())
            .IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.TryGetProperty("importId", out _)).IsFalse();
    }
}
