using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.CookbookSharing;

public class RecipeCopies
{
    private static readonly DateTimeOffset Then = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 18, 30, 0, TimeSpan.Zero);
    private static readonly Uri Page = new("https://example.com/pie");

    private static readonly Guid FlourId = Guid.NewGuid();
    private static readonly Guid ButterId = Guid.NewGuid();

    private static Recipe CreatePieRecipe(
        RecipeProvenance? provenance = null,
        CopiedFrom? copiedFrom = null
    ) =>
        new(
            Guid.NewGuid(),
            "Pie",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Crust",
                    [
                        new IngredientLine(
                            FlourId,
                            "1 1/2 cups flour",
                            Quantity.Exact(new Rational(3, 2), Unit.Cup),
                            "flour",
                            null
                        ),
                        new IngredientLine(
                            ButterId,
                            "2-3 tbsp butter",
                            Quantity.Range(2, 3, Unit.Tablespoon),
                            "butter",
                            "cold"
                        ),
                    ]
                ),
            ],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [
                        new Step(
                            Guid.NewGuid(),
                            "Rub the butter into the flour.",
                            [new IngredientLink(ButterId, 9, 6), new IngredientLink(FlourId, 24, 5)]
                        ),
                    ]
                ),
            ],
            Then,
            Then,
            4,
            provenance
        )
        {
            Tags = ["dessert"],
            Notes = ["Chill it."],
            PrepMinutes = 15,
            Yield = new RecipeYield(8, null, "slices"),
            CopiedFrom = copiedFrom,
        };

    private static Recipe CopyRecipe(Recipe original, Guid? id = null) =>
        RecipeCopier.CopyRecipe(
            original,
            id ?? Guid.NewGuid(),
            "Casey Cook's household",
            Guid.NewGuid(),
            Now
        );

    [Test]
    public async Task A_copy_is_a_new_recipe_at_version_one_made_now()
    {
        var original = CreatePieRecipe();
        var id = Guid.NewGuid();

        var copy = CopyRecipe(original, id);

        await Assert.That(copy.Id).IsEqualTo(id);
        await Assert.That(copy.Version).IsEqualTo(1);
        await Assert.That(copy.CreatedAt).IsEqualTo(Now);
        await Assert.That(copy.UpdatedAt).IsEqualTo(Now);
        await Assert.That(copy.Title).IsEqualTo("Pie");
        await Assert.That(copy.Yield).IsEqualTo(original.Yield);
        await Assert.That(copy.PrepMinutes).IsEqualTo(15);
        await Assert.That(copy.Notes).IsEquivalentTo(["Chill it."]);
    }

    [Test]
    public async Task Every_group_line_and_step_gets_a_new_id()
    {
        var original = CreatePieRecipe();

        var copy = CopyRecipe(original);

        await Assert
            .That(copy.IngredientGroups[0].Id)
            .IsNotEqualTo(original.IngredientGroups[0].Id);
        await Assert.That(copy.IngredientGroups[0].Name).IsEqualTo("Crust");
        await Assert.That(copy.StepGroups[0].Id).IsNotEqualTo(original.StepGroups[0].Id);
        await Assert
            .That(copy.StepGroups[0].Steps[0].Id)
            .IsNotEqualTo(original.StepGroups[0].Steps[0].Id);
        var oldLines = original.IngredientGroups[0].Lines.Select(l => l.Id).ToHashSet();
        await Assert
            .That(copy.IngredientGroups[0].Lines.Any(l => oldLines.Contains(l.Id)))
            .IsFalse();
        await Assert
            .That(copy.IngredientGroups[0].Lines.Select(l => l.Id).Distinct().Count())
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_steps_links_point_at_the_copys_own_lines_at_the_same_places()
    {
        var copy = CopyRecipe(CreatePieRecipe());
        var lines = copy.IngredientGroups[0].Lines;

        var links = copy.StepGroups[0].Steps[0].Links;

        await Assert.That(links).Count().IsEqualTo(2);
        await Assert.That(links[0]).IsEqualTo(new IngredientLink(lines[1].Id, 9, 6));
        await Assert.That(links[1]).IsEqualTo(new IngredientLink(lines[0].Id, 24, 5));
    }

    [Test]
    public async Task Amounts_are_kept_exactly_a_fraction_and_a_range()
    {
        var lines = CopyRecipe(CreatePieRecipe()).IngredientGroups[0].Lines;

        await Assert
            .That(lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Cup));
        await Assert.That(lines[0].Text).IsEqualTo("1 1/2 cups flour");
        await Assert.That(lines[1].Quantity).IsEqualTo(Quantity.Range(2, 3, Unit.Tablespoon));
        await Assert.That(lines[1].Food).IsEqualTo("butter");
        await Assert.That(lines[1].Note).IsEqualTo("cold");
    }

    [Test]
    public async Task A_copy_has_no_tags_cook_log_photo_or_warnings()
    {
        var original = CreatePieRecipe() with
        {
            Photo = new KungFood.Domain.RecipePhotos.RecipePhoto(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new KungFood.Domain.Blobs.BlobId(Guid.NewGuid()),
                KungFood.Domain.Images.ImageFormat.Jpeg,
                10,
                10,
                KungFood.Domain.RecipePhotos.RecipePhotoState.Ready,
                Guid.NewGuid(),
                Then
            ),
            FoodConflicts = [],
        };

        var copy = CopyRecipe(original);

        await Assert.That(copy.Tags).IsEmpty();
        await Assert.That(copy.CookLog).IsNull();
        await Assert.That(copy.Photo).IsNull();
        await Assert.That(copy.FoodConflicts).IsNull();
    }

    [Test]
    public async Task A_web_address_stays_as_a_plain_web_source_and_nothing_else_of_how_it_came_in()
    {
        var imported = new RecipeProvenance(
            Page,
            ExtractionSource.AssistantSaved,
            Guid.NewGuid(),
            Then,
            4,
            AiModel: "some-model",
            AssistantTokenName: "My assistant"
        );

        var provenance = CopyRecipe(CreatePieRecipe(imported)).Provenance!;

        await Assert.That(provenance.SourceUrl).IsEqualTo(Page);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Url);
        await Assert.That(provenance.ImportId).IsNull();
        await Assert.That(provenance.AiModel).IsNull();
        await Assert.That(provenance.AssistantTokenName).IsNull();
    }

    [Test]
    public async Task A_recipe_without_a_web_address_has_no_source()
    {
        await Assert.That(CopyRecipe(CreatePieRecipe()).Provenance).IsNull();
    }

    [Test]
    public async Task The_copy_names_the_household_the_cookbook_the_original_and_its_version()
    {
        var original = CreatePieRecipe();
        var cookbookId = Guid.NewGuid();

        var copy = RecipeCopier.CopyRecipe(
            original,
            Guid.NewGuid(),
            "Casey Cook's household",
            cookbookId,
            Now
        );

        await Assert
            .That(copy.CopiedFrom)
            .IsEqualTo(new CopiedFrom("Casey Cook's household", cookbookId, original.Id, 4, Now));
    }

    [Test]
    public async Task A_copy_of_a_copy_names_only_the_household_it_was_copied_from()
    {
        var first = new CopiedFrom("Alex's household", Guid.NewGuid(), Guid.NewGuid(), 2, Then);
        var original = CreatePieRecipe(copiedFrom: first);

        var copy = RecipeCopier.CopyRecipe(
            original,
            Guid.NewGuid(),
            "Casey Cook's household",
            Guid.NewGuid(),
            Now
        );

        await Assert.That(copy.CopiedFrom!.HouseholdName).IsEqualTo("Casey Cook's household");
        await Assert.That(copy.CopiedFrom.RecipeId).IsEqualTo(original.Id);
    }

    [Test]
    public async Task A_copy_drops_the_recipe_links_of_its_lines()
    {
        var original = CreatePieRecipe();
        var linked = original with
        {
            IngredientGroups =
            [
                original.IngredientGroups[0] with
                {
                    Lines =
                    [
                        original.IngredientGroups[0].Lines[0] with
                        {
                            SubRecipeId = Guid.NewGuid(),
                            SubRecipeTitle = "Pie crust",
                        },
                        original.IngredientGroups[0].Lines[1],
                    ],
                },
            ],
        };

        var lines = CopyRecipe(linked).IngredientGroups[0].Lines;

        await Assert.That(lines.Any(l => l.SubRecipeId is not null)).IsFalse();
        await Assert.That(lines.Any(l => l.SubRecipeTitle is not null)).IsFalse();
        await Assert.That(lines[0].Text).IsEqualTo("1 1/2 cups flour");
    }

    [Test]
    public async Task A_shared_recipe_never_says_where_it_was_copied_from()
    {
        var copied = CreatePieRecipe(
            copiedFrom: new CopiedFrom("Alex's household", Guid.NewGuid(), Guid.NewGuid(), 2, Then)
        );

        await Assert.That(SharedRecipe.HidePrivateParts(copied).CopiedFrom).IsNull();
    }
}
