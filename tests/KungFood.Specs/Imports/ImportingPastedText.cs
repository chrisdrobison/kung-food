using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Models;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class ImportingPastedText
{
    private const string Stew =
        "Smoky Lentil Stew\r\n\r\nIngredients\r\n1½ cups brown lentils, rinsed\r\n2 tbsp olive oil\r\n\r\nMethod\r\n1. Heat the oil in a pot.\r\n2. Add the lentils and simmer for 25 minutes.\r\n";

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Import> PastedAsync(
        SpecSystem system,
        SignedUpAccount who,
        string text
    )
    {
        var started = await system.Send<Result<Import>>(new StartImport(who.Caller, null, text));
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
    }

    private static CreateRecipe Reviewed(SignedUpAccount sam, Guid importId) =>
        new(
            sam.Caller,
            "Smoky Lentil Stew",
            [
                new IngredientGroupDraft(
                    null,
                    [new IngredientLineDraft("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupDraft(null, [new("Heat the oil in a pot.")])],
            importId
        );

    [Test]
    public async Task Starting_an_import_from_text_keeps_the_text_as_its_snapshot_and_drafts_it_without_any_fetch()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(new StartImport(sam.Caller, null, Stew));
        var settled = await ImportsSystem.SettledAsync(system, sam.Caller, started.Value.Id);

        var import = started.Value;
        await Assert.That(import.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(import.SourceUrl).IsNull();
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Fetched);
        await Assert.That(system.Fake<FakePageFetcher>().Requested).IsEmpty();

        var normalised = Stew.Replace("\r\n", "\n");
        var bytes = Encoding.UTF8.GetBytes(normalised);
        var snapshot = import.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsNull();
        await Assert.That(snapshot.ContentType).IsEqualTo("text/plain");
        await Assert.That(snapshot.Charset).IsEqualTo("utf-8");
        await Assert.That(snapshot.Size).IsEqualTo(bytes.Length);
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(bytes)));
        await Assert.That(snapshot.FetchedAt).IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
        var stored = await system
            .Fake<InMemoryBlobStore>()
            .ReadAsync(sam.Caller.HouseholdId, snapshot.Blob);
        await Assert.That(stored!.ContentType).IsEqualTo("text/plain; charset=utf-8");
        await Assert.That(Encoding.UTF8.GetString(stored.Content)).IsEqualTo(normalised);

        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = settled.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractedMethod.PastedText);
        await Assert.That(draft.Title).IsEqualTo("Smoky Lentil Stew");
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
        await Assert.That(system.Fake<FakeModelGateway>().Asked).IsEmpty();
    }

    [Test]
    public async Task The_pasted_text_is_returned_by_the_read_only_while_the_import_is_drafted()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var drafted = await PastedAsync(system, sam, Stew);

        var whileDrafted = await system.Send<Result<Import>>(new GetImport(sam.Caller, drafted.Id));
        await system.Send<Result<Recipe>>(Reviewed(sam, drafted.Id));
        var afterSaving = await system.Send<Result<Import>>(new GetImport(sam.Caller, drafted.Id));

        await Assert.That(whileDrafted.Value.Text).IsEqualTo(Stew.Replace("\r\n", "\n"));
        await Assert.That(afterSaving.Value.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(afterSaving.Value.Text).IsNull();
    }

    [Test]
    public async Task Text_the_reader_cannot_split_is_drafted_as_one_block_to_sort_by_hand_with_no_model_and_nothing_lost()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        const string body =
            "Stir a cup of lentils into two cups of water.\nSimmer for 25 minutes, then add the oil.";

        var import = await PastedAsync(system, sam, $"Smoky Lentil Stew\n{body}");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Unsplit).IsTrue();
        await Assert.That(draft.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert.That(draft.IngredientGroups).IsEmpty();
        await Assert.That(draft.StepGroups.Single().Steps).IsEquivalentTo([body]);
        await Assert.That(draft.HasAiMarks).IsFalse();
    }

    [Test]
    public async Task A_model_fills_only_what_the_reader_lacks_from_the_pasted_text_and_the_method_stays_pasted_text()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var text = "Smoky Lentil Stew\nIngredients\n2 tbsp olive oil\nHeat the oil in a pot.";
        system
            .Fake<FakeModelGateway>()
            .Answers(
                new PageGapsAnswer(null, [], ["Heat the oil in a pot.", "Invented step."]),
                ModelsSystem.Used(500, 100)
            );

        var import = await PastedAsync(system, sam, text);

        var draft = import.Draft!;
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(false, false, true));
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo(["Heat the oil in a pot."]);
        await Assert.That(draft.Method).IsEqualTo(ExtractedMethod.PastedText);
        await Assert.That(draft.HasAiMarks).IsTrue();
        await Assert.That(system.Fake<FakeModelGateway>().Asked.Single().Input).Contains(text);
    }

    [Test]
    public async Task A_model_that_gives_ingredients_and_steps_for_unsplit_text_replaces_the_block_under_the_found_in_the_text_check()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var text = "Smoky Lentil Stew\nSimmer 1 cup lentils with 2 tbsp olive oil for 25 minutes.";
        system
            .Fake<FakeModelGateway>()
            .Answers(
                new PageGapsAnswer(
                    null,
                    ["1 cup lentils", "2 tbsp olive oil", "3 bay leaves"],
                    ["Simmer 1 cup lentils with 2 tbsp olive oil for 25 minutes."]
                ),
                ModelsSystem.Used(500, 100)
            );

        var import = await PastedAsync(system, sam, text);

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
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await PastedAsync(system, sam, "Stew\nSimmer lentils.");

        await Assert.That(import.Draft!.Unsplit).IsTrue();
        await Assert.That(system.Fake<FakeModelGateway>().Asked.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("")]
    [Arguments("   \r\n\t ")]
    public async Task Blank_text_is_refused_and_nothing_is_recorded_or_stored(string text)
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(new StartImport(sam.Caller, null, text));

        await Assert.That(started.HasError<ImportTextInvalid>()).IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(0);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task Text_over_the_limit_is_refused_and_text_at_the_limit_is_taken()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var over = await system.Send<Result<Import>>(
            new StartImport(sam.Caller, null, new string('a', ImportRules.TextMaxLength + 1))
        );
        var at = await system.Send<Result<Import>>(
            new StartImport(sam.Caller, null, new string('a', ImportRules.TextMaxLength))
        );

        await Assert.That(over.HasError<ImportTextInvalid>()).IsTrue();
        await Assert.That(at.IsSuccess).IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Giving_both_an_address_and_text_is_refused_and_giving_neither_is_the_old_address_refusal()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var both = await system.Send<Result<Import>>(
            new StartImport(sam.Caller, ImportsSystem.Page.AbsoluteUri, Stew)
        );
        var neither = await system.Send<Result<Import>>(new StartImport(sam.Caller, null, null));

        await Assert.That(both.HasError<ImportSourceAmbiguous>()).IsTrue();
        await Assert.That(neither.HasError<ImportUrlInvalid>()).IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(0);
        await Assert.That(system.Fake<FakePageFetcher>().Requested).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_read_a_pasted_text_import_or_its_text()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var import = await PastedAsync(system, sam, Stew);

        var alexReads = await system.Send<Result<Import>>(new GetImport(alex.Caller, import.Id));
        await system.Send(new DraftImport(alex.Caller, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task Saving_the_draft_records_that_the_recipe_came_from_pasted_text_with_no_address()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await PastedAsync(system, sam, Stew);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsNull();
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.PastedText);
        await Assert.That(provenance.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
        await Assert.That(provenance.ImportedAt).IsEqualTo(import.Snapshot!.FetchedAt);
        await Assert.That(provenance.AiModel).IsNull();
    }

    [Test]
    public async Task Undoing_a_saved_pasted_text_import_removes_the_recipe_and_the_text_and_leaves_the_import_undone()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await PastedAsync(system, sam, Stew);
        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var undone = await system.Send<Result<Import>>(
            new UndoImport(sam.Caller, import.Id, false)
        );

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(undone.Value.Status).IsEqualTo(ImportStatus.Undone);
        await Assert.That(undone.Value.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(undone.Value.Snapshot).IsNull();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
        var recipe = await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id));
        await Assert.That(recipe.HasError<NoSuchRecipe>()).IsTrue();
        var read = await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id));
        await Assert.That(read.Value.Status).IsEqualTo(ImportStatus.Undone);
        await Assert.That(read.Value.Text).IsNull();
    }
}
