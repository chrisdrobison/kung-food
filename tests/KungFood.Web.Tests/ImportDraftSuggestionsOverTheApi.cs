using KungFood.Contracts;
using KungFood.Domain.Imports;
using KungFood.Web.Mapping;

namespace KungFood.Web.Tests;

// What an import's draft offers the recipe form: the yield and times read by code, and the page's tags.
public class ImportDraftSuggestionsOverTheApi
{
    [Test]
    public async Task An_import_draft_gives_the_yield_read_by_code_and_times_rounded_up_to_minutes()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/chili"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Chili",
                    Ingredients = ["1 onion"],
                    StepSections = [new(null, ["Cook."])],
                    Yield = "Serves 6",
                    PrepTime = TimeSpan.FromSeconds(601),
                    CookTime = TimeSpan.FromMinutes(30),
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert.That(draft.Yield).IsEqualTo("Serves 6");
        await Assert
            .That(draft.ParsedYield)
            .IsEqualTo(new YieldDetail(new Fraction(6, 1), null, "servings"));
        await Assert.That(draft.PrepMinutes).IsEqualTo(11);
        await Assert.That(draft.CookMinutes).IsEqualTo(30);
        await Assert.That(draft.TotalMinutes).IsNull();
        await Assert.That(draft.PrepTimeSeconds).IsEqualTo(601);
    }

    [Test]
    public async Task An_import_draft_without_a_yield_has_none()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/chili"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Chili",
                    Ingredients = ["1 onion"],
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert.That(draft.ParsedYield).IsNull();
        await Assert.That(draft.PrepMinutes).IsNull();
    }

    [Test]
    public async Task An_import_draft_gives_the_tags_the_page_offers()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/chili"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Chili",
                    Ingredients = ["1 onion"],
                    Keywords = ["weeknight, one pot"],
                    Categories = ["Dinner"],
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert
            .That(string.Join("|", draft.SuggestedTags!))
            .IsEqualTo("weeknight|one pot|Dinner");
    }
}
