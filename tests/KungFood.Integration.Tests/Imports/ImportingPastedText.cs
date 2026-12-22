using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class ImportingPastedText
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly DateTimeOffset Afternoon = new(2026, 12, 9, 14, 30, 0, TimeSpan.Zero);

    private static string CreateStewText(string title) =>
        $"{title}\r\n\r\nIngredients\r\n1½ cups brown lentils, rinsed\r\n2 tbsp olive oil\r\n\r\nMethod\r\n1. Heat the oil in a pot.\r\n2. Add the lentils and simmer for 25 minutes.\r\n";

    private static string CreateTitle() => $"Smoky Lentil Stew {Guid.NewGuid():N}";

    private static ModelUsage CreateUsage(long inputTokens, long outputTokens) =>
        new("a-model", inputTokens, outputTokens, new ModelPrice(1m, 5m));

    private async Task<Import> ImportTextAsync(Caller who, string text)
    {
        var started = await App.Send<Result<Import>>(new StartImport(who, null, text));
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private static CreateRecipe CreateReviewedRecipe(Caller sam, Guid importId) =>
        new(
            sam,
            "Smoky Lentil Stew",
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Heat the oil in a pot.")])],
            importId
        );

    [Test]
    public async Task Starting_an_import_from_text_keeps_the_text_as_its_snapshot_and_drafts_it()
    {
        App.Clock.Set(Afternoon);
        var sam = await App.CreateHouseholdAsync();
        var title = CreateTitle();
        var stew = CreateStewText(title);

        var started = await App.Send<Result<Import>>(new StartImport(sam, null, stew));
        var settled = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Value.Id);

        var import = started.Value;
        await Assert.That(import.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(import.SourceUrl).IsNull();
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Fetched);

        var normalised = stew.Replace("\r\n", "\n");
        var bytes = Encoding.UTF8.GetBytes(normalised);
        var snapshot = import.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsNull();
        await Assert.That(snapshot.ContentType).IsEqualTo("text/plain");
        await Assert.That(snapshot.Charset).IsEqualTo("utf-8");
        await Assert.That(snapshot.Size).IsEqualTo(bytes.Length);
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(bytes)));
        await Assert.That(snapshot.FetchedAt).IsEqualTo(App.Clock.GetUtcNow());
        var stored = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, snapshot.Blob)
        );
        await Assert.That(stored!.ContentType).IsEqualTo("text/plain; charset=utf-8");
        await Assert.That(Encoding.UTF8.GetString(stored.Content)).IsEqualTo(normalised);

        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = settled.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.PastedText);
        await Assert.That(draft.Title).IsEqualTo(title);
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1½ cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo([
                "Heat the oil in a pot.",
                "Add the lentils and simmer for 25 minutes.",
            ]);
        await Assert.That(draft.Unsplit).IsFalse();
        await Assert.That(draft.HasAiMarks).IsFalse();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(title))).IsEmpty();
    }

    [Test]
    public async Task The_pasted_text_is_returned_by_the_read_only_while_the_import_is_drafted()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = CreateStewText(CreateTitle());
        var drafted = await ImportTextAsync(sam, stew);

        var whileDrafted = await App.Send<Result<Import>>(new GetImport(sam, drafted.Id));
        await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, drafted.Id));
        var afterSaving = await App.Send<Result<Import>>(new GetImport(sam, drafted.Id));

        await Assert.That(whileDrafted.Value.Text).IsEqualTo(stew.Replace("\r\n", "\n"));
        await Assert.That(afterSaving.Value.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(afterSaving.Value.Text).IsNull();
    }

    [Test]
    public async Task Text_the_reader_cannot_split_is_drafted_as_one_block_to_sort_by_hand_with_no_model_and_nothing_lost()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateTitle();
        const string body =
            "Stir a cup of lentils into two cups of water.\nSimmer for 25 minutes, then add the oil.";

        var import = await ImportTextAsync(sam, $"{title}\n{body}");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Unsplit).IsTrue();
        await Assert.That(draft.Title).IsEqualTo(title);
        await Assert.That(draft.IngredientGroups).IsEmpty();
        await Assert.That(draft.StepGroups.Single().Steps).IsEquivalentTo([body]);
        await Assert.That(draft.HasAiMarks).IsFalse();
    }

    [Test]
    public async Task A_model_fills_only_what_the_reader_lacks_from_the_pasted_text_and_the_method_stays_pasted_text()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateTitle();
        var text = $"{title}\nIngredients\n2 tbsp olive oil\nHeat the oil in a pot.";
        App.Models.Answer(
            ModelAsk.Mentioning(title),
            new ModelRecipeAnswer(
                null,
                [],
                [new(null, ["Heat the oil in a pot.", "Invented step."])]
            ),
            CreateUsage(500, 100)
        );

        var import = await ImportTextAsync(sam, text);

        var draft = import.Draft!;
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(false, false, true));
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo(["Heat the oil in a pot."]);
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.PastedText);
        await Assert.That(draft.HasAiMarks).IsTrue();
        await Assert
            .That(App.Models.GetAsks(ModelAsk.Mentioning(title)).Single().Input)
            .Contains(text);
    }

    [Test]
    public async Task A_model_that_gives_ingredients_and_steps_for_unsplit_text_replaces_the_block_under_the_found_in_the_text_check()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateTitle();
        var text = $"{title}\nSimmer 1 cup lentils with 2 tbsp olive oil for 25 minutes.";
        App.Models.Answer(
            ModelAsk.Mentioning(title),
            new ModelRecipeAnswer(
                null,
                [new(null, ["1 cup lentils", "2 tbsp olive oil", "3 bay leaves"])],
                [new(null, ["Simmer 1 cup lentils with 2 tbsp olive oil for 25 minutes."])]
            ),
            CreateUsage(500, 100)
        );

        var import = await ImportTextAsync(sam, text);

        var draft = import.Draft!;
        await Assert.That(draft.Unsplit).IsFalse();
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(false, true, true));
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1 cup lentils", "2 tbsp olive oil"]);
    }

    [Test]
    public async Task A_refused_model_leaves_unsplit_text_as_the_reader_gave_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateTitle();

        var import = await ImportTextAsync(sam, $"{title}\nSimmer lentils.");

        await Assert.That(import.Draft!.Unsplit).IsTrue();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(title)).Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("")]
    [Arguments("   \r\n\t ")]
    public async Task Blank_text_is_refused_and_nothing_is_recorded_or_stored(string text)
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(new StartImport(sam, null, text));

        await Assert.That(started.HasError<ImportTextInvalid>()).IsTrue();
        await Assert.That(await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task Text_over_the_limit_is_refused_and_text_at_the_limit_is_taken()
    {
        var sam = await App.CreateHouseholdAsync();

        var over = await App.Send<Result<Import>>(
            new StartImport(sam, null, new string('a', ImportRules.TextMaxLength + 1))
        );
        var at = await App.Send<Result<Import>>(
            new StartImport(sam, null, new string('a', ImportRules.TextMaxLength))
        );

        await Assert.That(over.HasError<ImportTextInvalid>()).IsTrue();
        await Assert.That(at.IsSuccess).IsTrue();
        await Assert
            .That((await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).Count)
            .IsEqualTo(1);
    }

    [Test]
    public async Task Giving_both_an_address_and_text_is_refused_and_giving_neither_is_the_old_address_refusal()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();

        var both = await App.Send<Result<Import>>(
            new StartImport(sam, url.AbsoluteUri, CreateStewText(CreateTitle()))
        );
        var neither = await App.Send<Result<Import>>(new StartImport(sam, null, null));

        await Assert.That(both.HasError<ImportSourceAmbiguous>()).IsTrue();
        await Assert.That(neither.HasError<ImportUrlInvalid>()).IsTrue();
        await Assert.That(await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).IsEmpty();
        await Assert.That(App.Pages.CountPageRequests(url)).IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_cannot_read_a_pasted_text_import_or_its_text()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var import = await ImportTextAsync(sam, CreateStewText(CreateTitle()));

        var alexReads = await App.Send<Result<Import>>(new GetImport(alex, import.Id));
        await App.Send(new BuildImportDraft(alex, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task Saving_the_draft_records_that_the_recipe_came_from_pasted_text_with_no_address()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportTextAsync(sam, CreateStewText(CreateTitle()));

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsNull();
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.PastedText);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Text);
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
        await Assert.That(provenance.ImportedAt).IsEqualTo(import.Snapshot!.FetchedAt);
        await Assert.That(provenance.AiModel).IsNull();
    }
}
