using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Specs.Eaters;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class DraftingAnImport
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Import> ImportedAsync(
        SpecSystem system,
        SignedUpAccount sam,
        FetchedPage page,
        ExtractedRecipe? recipe
    )
    {
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        if (recipe is not null)
            system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, recipe);
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        return await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);
    }

    [Test]
    public async Task A_page_with_a_recipe_gives_a_draft_with_its_title_ingredients_and_steps_and_every_line_keeps_its_text()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            ImportsSystem.Pancakes()
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Failure).IsNull();
        var draft = import.Draft!;
        await Assert.That(draft.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(l => l.Text))
            .IsEquivalentTo(["1 1/2 cups flour, sifted", "2 eggs"]);
        await Assert.That(draft.StepGroups.Single().Steps).IsEquivalentTo(["Whisk.", "Fry."]);
        await Assert.That(draft.Completeness.IsGoodEnough).IsTrue();
        await Assert.That(import.Snapshot).IsNotNull();
    }

    [Test]
    public async Task A_line_the_parser_cannot_read_is_flagged_and_kept_as_written_beside_a_line_it_can()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var recipe = ImportsSystem.Pancakes() with { Ingredients = ["2 eggs", "~~ ??? ~~"] };

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            recipe
        );

        var lines = import.Draft!.IngredientGroups.Single().Lines;
        await Assert.That(lines[0].Unsure).IsFalse();
        await Assert.That(lines[0].Food).IsEqualTo("eggs");
        await Assert.That(lines[1].Text).IsEqualTo("~~ ??? ~~");
        await Assert.That(lines[1].Unsure).IsTrue();
        await Assert.That(lines[1].Quantity).IsNull();
        await Assert.That(lines[1].Food).IsNull();
    }

    [Test]
    public async Task A_page_with_no_recipe_fails_the_import_as_nothing_readable_with_no_draft_and_keeps_its_snapshot()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Just a blog post</html>"),
            null
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(import.Draft).IsNull();
        await Assert.That(import.Snapshot).IsNotNull();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_with_no_title_no_ingredients_and_no_steps_is_nothing_readable()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var empty = new ExtractedRecipe
        {
            ImageUrl = "https://recipes.example/p.jpg",
            Method = ExtractedMethod.Microdata,
        };

        var import = await ImportedAsync(system, sam, ImportsSystem.PageOf("<html/>"), empty);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(import.Draft).IsNull();
    }

    [Test]
    public async Task A_page_that_gives_a_title_and_ingredients_but_no_steps_still_gives_a_draft_that_says_what_is_missing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var partial = ImportsSystem.Pancakes() with { StepSections = [], ImageUrl = null };

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            partial
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.StepGroups).IsEmpty();
        await Assert.That(import.Draft.Completeness.HasName).IsTrue();
        await Assert.That(import.Draft.Completeness.HasSteps).IsFalse();
        await Assert.That(import.Draft.Completeness.HasImage).IsFalse();
    }

    [Test]
    public async Task The_reader_is_given_the_snapshot_decoded_with_the_charset_the_site_named_and_the_final_address()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var final = new Uri("https://www.recipes.example/pancakes");
        var latin1 = CodePagesEncoding().GetBytes("<html>Crème brûlée</html>");

        await ImportedAsync(
            system,
            sam,
            new FetchedPage(latin1, final, "text/html", "windows-1252"),
            ImportsSystem.Pancakes()
        );

        var read = system.Fake<FakeRecipePageReader>().Reads.Single();
        await Assert.That(read.Html).IsEqualTo("<html>Crème brûlée</html>");
        await Assert.That(read.PageUrl).IsEqualTo(final);
    }

    [Test]
    public async Task A_page_that_could_not_be_fetched_is_never_read()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakePageFetcher>().Refuse(ImportsSystem.Page, ImportFailure.BadStatus);

        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var import = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.BadStatus);
        await Assert.That(system.Fake<FakeRecipePageReader>().Reads).IsEmpty();
    }

    [Test]
    public async Task Drafting_the_same_import_twice_reads_the_snapshot_again_and_leaves_the_same_draft()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var first = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            ImportsSystem.Pancakes()
        );

        await system.Send(new DraftImport(sam.Caller, first.Id));
        await system.Send(new DraftImport(sam.Caller, first.Id));

        var again = (await system.Send<Result<Import>>(new GetImport(sam.Caller, first.Id))).Value;
        await Assert.That(again.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(system.Fake<FakeRecipePageReader>().Reads.Count).IsEqualTo(3);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        await AssertSameDraft(again.Draft!, first.Draft!);
    }

    [Test]
    public async Task Drafting_an_import_that_already_has_a_draft_replaces_it_with_what_the_snapshot_gives_now()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var first = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            ImportsSystem.Pancakes()
        );
        system
            .Fake<FakeRecipePageReader>()
            .Serve(ImportsSystem.Page, ImportsSystem.Pancakes() with { Title = "Better Pancakes" });

        await system.Send(new DraftImport(sam.Caller, first.Id));

        var again = (await system.Send<Result<Import>>(new GetImport(sam.Caller, first.Id))).Value;
        await Assert.That(again.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(again.Draft!.Title).IsEqualTo("Better Pancakes");
        await Assert.That(again.Snapshot).IsEqualTo(first.Snapshot);
    }

    [Test]
    public async Task Drafting_an_import_that_is_queued_failed_or_not_there_does_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var release = system.Fake<FakePageFetcher>().Hold();
        var queued = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        await system.Send(new DraftImport(sam.Caller, queued.Id));
        await system.Send(new DraftImport(sam.Caller, Guid.NewGuid()));
        release();
        var failed = await ImportsSystem.SettledAsync(system, sam.Caller, queued.Id);
        var readsBefore = system.Fake<FakeRecipePageReader>().Reads.Count;

        await system.Send(new DraftImport(sam.Caller, failed.Id));

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(system.Fake<FakeRecipePageReader>().Reads.Count).IsEqualTo(readsBefore);
    }

    [Test]
    public async Task A_member_of_another_household_cannot_make_an_import_draft()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var fetched = await ImportedAsync(
            system,
            sam,
            ImportsSystem.PageOf("<html>Pancakes</html>"),
            ImportsSystem.Pancakes()
        );
        var readsBefore = system.Fake<FakeRecipePageReader>().Reads.Count;

        await system.Send(new DraftImport(alex.Caller, fetched.Id));

        await Assert.That(system.Fake<FakeRecipePageReader>().Reads.Count).IsEqualTo(readsBefore);
    }

    private static async Task AssertSameDraft(ImportDraft actual, ImportDraft expected)
    {
        await Assert.That(actual.Title).IsEqualTo(expected.Title);
        await Assert
            .That(actual.IngredientGroups.SelectMany(g => g.Lines))
            .IsEquivalentTo(expected.IngredientGroups.SelectMany(g => g.Lines));
        await Assert
            .That(actual.StepGroups.SelectMany(g => g.Steps))
            .IsEquivalentTo(expected.StepGroups.SelectMany(g => g.Steps));
        await Assert.That(actual.Completeness).IsEqualTo(expected.Completeness);
    }

    private static Encoding CodePagesEncoding() =>
        CodePagesEncodingProvider.Instance.GetEncoding("windows-1252")!;
}
