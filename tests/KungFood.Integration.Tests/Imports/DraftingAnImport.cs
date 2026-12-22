using System.Text;
using KungFood.Application.Imports;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class DraftingAnImport
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly string[] Eggs = ["1 1/2 cups flour, sifted", "2 eggs"];

    private static readonly string[] Steps = ["Whisk.", "Fry."];

    private async Task<Import> ImportPageAsync(Caller sam, FetchedPage page, Uri url)
    {
        App.Pages.Serve(url, page);
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        return await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
    }

    private async Task<Import> ImportPageAsync(Caller sam, string html)
    {
        var url = App.Pages.CreateUrl();
        return await ImportPageAsync(
            sam,
            new FetchedPage(Encoding.UTF8.GetBytes(html), url, "text/html"),
            url
        );
    }

    [Test]
    public async Task A_page_with_a_recipe_gives_a_draft_with_its_title_ingredients_and_steps_and_every_line_keeps_its_text()
    {
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportPageAsync(sam, ImportScenes.CreatePancakesHtml());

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
        var sam = await App.CreateHouseholdAsync();
        var html = RecipePageHtml.BuildRecipePage(
            "Buttermilk Pancakes",
            ["2 eggs", "~~ ??? ~~"],
            Steps
        );

        var import = await ImportPageAsync(sam, html);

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
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportPageAsync(sam, "<html>Just a blog post</html>");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(import.Draft).IsNull();
        await Assert.That(import.Snapshot).IsNotNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_with_no_title_no_ingredients_and_no_steps_is_nothing_readable()
    {
        var sam = await App.CreateHouseholdAsync();
        var html = RecipePageHtml.BuildRecipePage(
            null,
            [],
            [],
            image: "https://recipes.example/p.jpg"
        );

        var import = await ImportPageAsync(sam, html);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(import.Draft).IsNull();
    }

    [Test]
    public async Task A_page_that_gives_a_title_and_ingredients_but_no_steps_still_gives_a_draft_that_says_what_is_missing()
    {
        var sam = await App.CreateHouseholdAsync();
        var html = RecipePageHtml.BuildRecipePage("Buttermilk Pancakes", Eggs, []);

        var import = await ImportPageAsync(sam, html);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.StepGroups).IsEmpty();
        await Assert.That(import.Draft.Completeness.HasName).IsTrue();
        await Assert.That(import.Draft.Completeness.HasSteps).IsFalse();
        await Assert.That(import.Draft.Completeness.HasImage).IsFalse();
    }

    [Test]
    public async Task The_reader_is_given_the_snapshot_decoded_with_the_charset_the_site_named_and_the_final_address()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        var final = new Uri($"https://www.recipes.example/{Guid.NewGuid():N}/pancakes");
        var html = RecipePageHtml.BuildRecipePage("Crème brûlée", Eggs, Steps, image: "p.jpg");
        var latin1 = CodePagesEncodingProvider.Instance.GetEncoding("windows-1252")!.GetBytes(html);

        var import = await ImportPageAsync(
            sam,
            new FetchedPage(latin1, final, "text/html", "windows-1252"),
            url
        );

        await Assert.That(import.Draft!.Title).IsEqualTo("Crème brûlée");
        await Assert.That(import.Snapshot!.FinalUrl).IsEqualTo(final);
        await Assert.That(import.Draft.ImageUrl).IsEqualTo(new Uri(final, "p.jpg").AbsoluteUri);
    }

    [Test]
    public async Task A_page_that_could_not_be_fetched_is_never_read()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.Refuse(url, ImportFailure.BadStatus);

        var started = await ImportScenes.StartImportAsync(App, sam, url);
        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.BadStatus);
        await Assert.That(import.Draft).IsNull();
    }

    [Test]
    public async Task Drafting_the_same_import_twice_reads_the_snapshot_again_and_leaves_the_same_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await ImportPageAsync(sam, ImportScenes.CreatePancakesHtml());

        await App.Send(new BuildImportDraft(sam, first.Id));
        await App.Send(new BuildImportDraft(sam, first.Id));

        var again = await ImportScenes.ReadAsync(App, sam, first.Id);
        await Assert.That(again.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await AssertSameDraft(again.Draft!, first.Draft!);
    }

    [Test]
    public async Task Drafting_an_import_that_already_has_a_draft_replaces_it_with_what_the_snapshot_gives_now()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = $"Better Pancakes {Guid.NewGuid():N}";
        var first = await ImportPageAsync(sam, CreateUntitledPage(title));
        App.Models.Answer(
            ModelAsk.Mentioning(title),
            new ModelRecipeAnswer(title, [], []),
            new ModelUsage("a-model", 500, 100, new ModelPrice(1m, 5m))
        );

        await App.Send(new BuildImportDraft(sam, first.Id));

        var again = await ImportScenes.ReadAsync(App, sam, first.Id);
        await Assert.That(first.Draft!.Title).IsNull();
        await Assert.That(again.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(again.Draft!.Title).IsEqualTo(title);
        await Assert.That(again.Snapshot).IsEqualTo(first.Snapshot);
    }

    [Test]
    public async Task Drafting_an_import_that_is_queued_failed_or_not_there_does_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        var release = App.Pages.Hold(url);
        var queued = await ImportScenes.StartImportAsync(App, sam, url);
        await App.Send(new BuildImportDraft(sam, queued.Id));
        await App.Send(new BuildImportDraft(sam, Guid.NewGuid()));
        var whileQueued = await ImportScenes.ReadAsync(App, sam, queued.Id);
        release();
        var failed = await ImportScenes.WaitUntilSettledAsync(App, sam, queued.Id);

        await App.Send(new BuildImportDraft(sam, failed.Id));

        await Assert.That(whileQueued.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(whileQueued.Draft).IsNull();
        var after = await ImportScenes.ReadAsync(App, sam, failed.Id);
        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(after.Draft).IsNull();
    }

    [Test]
    public async Task A_member_of_another_household_cannot_make_an_import_draft()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var title = $"Better Pancakes {Guid.NewGuid():N}";
        var fetched = await ImportPageAsync(sam, CreateUntitledPage(title));
        App.Models.Answer(
            ModelAsk.Mentioning(title),
            new ModelRecipeAnswer(title, [], []),
            new ModelUsage("a-model", 500, 100, new ModelPrice(1m, 5m))
        );
        var asksBefore = App.Models.GetAsks(ModelAsk.Mentioning(title)).Count;

        await App.Send(new BuildImportDraft(alex, fetched.Id));

        await Assert
            .That(App.Models.GetAsks(ModelAsk.Mentioning(title)).Count)
            .IsEqualTo(asksBefore);
        var after = await ImportScenes.ReadAsync(App, sam, fetched.Id);
        await Assert.That(after.Draft!.Title).IsNull();
    }

    /// <summary>A page whose recipe title is on the page but not in its data.</summary>
    private static string CreateUntitledPage(string visibleTitle) =>
        RecipePageHtml
            .BuildRecipePage(null, Eggs, Steps)
            .Replace("<h1></h1>", $"<h1>{visibleTitle}</h1>");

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
}
