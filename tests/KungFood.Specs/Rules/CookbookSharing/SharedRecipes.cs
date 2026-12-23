using KungFood.Domain.CookbookSharing;
using KungFood.Domain.CookLog;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.CookbookSharing;

public class SharedRecipes
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Uri Page = new("https://example.com/pancakes");

    private static Recipe CreatePancakes(RecipeProvenance? provenance) =>
        new(Guid.NewGuid(), "Pancakes", [], [], Now, Now, 3, provenance)
        {
            Tags = ["breakfast"],
            CookLog = new CookLogSummary(DateOnly.FromDateTime(Now.Date), 2, []),
            Notes = ["Rest the batter."],
            PrepMinutes = 5,
        };

    [Test]
    public async Task A_shared_recipe_keeps_its_content_and_loses_its_cook_log_and_tags()
    {
        var shared = SharedRecipe.HidePrivateParts(CreatePancakes(null));

        await Assert.That(shared.Title).IsEqualTo("Pancakes");
        await Assert.That(shared.Notes).IsEquivalentTo(["Rest the batter."]);
        await Assert.That(shared.PrepMinutes).IsEqualTo(5);
        await Assert.That(shared.Tags).IsEmpty();
        await Assert.That(shared.CookLog).IsNull();
        await Assert.That(shared.Provenance).IsNull();
    }

    [Test]
    public async Task An_imported_recipe_keeps_only_the_address_of_the_page()
    {
        var imported = new RecipeProvenance(
            Page,
            ExtractionSource.JsonLd,
            Guid.NewGuid(),
            Now,
            4,
            AiModel: "some-model",
            FileName: "scan.pdf"
        );

        var provenance = SharedRecipe.HidePrivateParts(CreatePancakes(imported)).Provenance!;

        await Assert.That(provenance.SourceUrl).IsEqualTo(Page);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Url);
        await Assert.That(provenance.ImportId).IsNull();
        await Assert.That(provenance.AiModel).IsNull();
        await Assert.That(provenance.FileName).IsNull();
        await Assert.That(provenance.AssistantTokenName).IsNull();
        await Assert.That(provenance.AssistantTokenId).IsNull();
    }

    [Test]
    public async Task A_recipe_an_assistant_saved_with_an_address_comes_out_as_a_plain_web_source()
    {
        var saved = new RecipeProvenance(
            Page,
            ExtractionSource.AssistantSaved,
            null,
            Now,
            0,
            AssistantTokenName: "My assistant",
            AssistantTokenId: Guid.NewGuid()
        );

        var provenance = SharedRecipe.HidePrivateParts(CreatePancakes(saved)).Provenance!;

        await Assert.That(provenance.SourceUrl).IsEqualTo(Page);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Url);
        await Assert.That(provenance.AssistantTokenName).IsNull();
        await Assert.That(provenance.AssistantTokenId).IsNull();
    }

    [Test]
    public async Task A_recipe_from_a_file_or_pasted_text_has_no_source_to_show()
    {
        var pasted = new RecipeProvenance(
            null,
            ExtractionSource.PastedText,
            Guid.NewGuid(),
            Now,
            1
        );

        await Assert
            .That(SharedRecipe.HidePrivateParts(CreatePancakes(pasted)).Provenance)
            .IsNull();
    }

    [Test]
    public async Task A_listed_recipe_has_no_tags_last_cooked_date_verdicts_or_cookbooks()
    {
        var listing = new RecipeListing(
            Guid.NewGuid(),
            "Pancakes",
            Now,
            Tags: ["breakfast"],
            LastCookedOn: new DateOnly(2026, 12, 1),
            TotalMinutes: 20,
            Verdicts:
            [
                new ListedVerdict(Guid.NewGuid(), "Sam", Verdict.Loved, new DateOnly(2026, 12, 1)),
            ],
            CookbookIds: [Guid.NewGuid()]
        );

        var shared = SharedRecipe.HideListingPrivateParts(listing);

        await Assert.That(shared.Title).IsEqualTo("Pancakes");
        await Assert.That(shared.TotalMinutes).IsEqualTo(20);
        await Assert.That(shared.Tags).IsNull();
        await Assert.That(shared.LastCookedOn).IsNull();
        await Assert.That(shared.Verdicts).IsNull();
        await Assert.That(shared.CookbookIds).IsNull();
    }

    [Test]
    public async Task A_link_works_for_seven_days_from_the_moment_it_is_made()
    {
        var issued = CookbookShareRules.Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now);

        await Assert.That(CookbookShareRules.Lifetime).IsEqualTo(TimeSpan.FromDays(7));
        await Assert.That(issued.Share.ExpiresAt).IsEqualTo(Now + TimeSpan.FromDays(7));
        await Assert.That(CookbookShareRules.HashToken(issued.Token)).IsNotNull();
        await Assert.That(CookbookShareRules.HashToken("short")).IsNull();
    }
}
