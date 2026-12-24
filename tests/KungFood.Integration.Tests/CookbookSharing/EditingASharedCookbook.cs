using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.CookbookSharing;

/// <summary>Household B editing A's shared cookbook (issue 366); C is a stranger.</summary>
public class EditingASharedCookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Cookbook Cookbook, Recipe Pie)> ShareForEditingAsync(
        Caller a,
        Caller b,
        CookbookShareRole role = CookbookShareRole.Editor,
        params string[] more
    )
    {
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var pie = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pie",
                    [
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("2 cups flour", 2, 1, "cup", "flour", null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new StepInput("Bake it.")])],
                    Facts: new RecipeFactsInput(Tags: ["dessert", "Sunday"]),
                    Provenance: new RecipeProvenance(
                        new Uri("https://example.com/pie"),
                        ExtractionSource.JsonLd,
                        null,
                        DateTimeOffset.UtcNow,
                        1
                    )
                )
            )
        ).Value;
        await App.Add(a, cookbook, pie);
        foreach (var title in more)
            await App.Add(a, cookbook, await App.MakeRecipe(a, title));
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, role));
        return (cookbook, pie);
    }

    private async Task<Recipe> ReadSharedRecipeAsync(
        Caller reader,
        Cookbook cookbook,
        Guid recipeId
    ) => (await App.Send<Result<Recipe>>(new GetSharedRecipe(reader, cookbook.Id, recipeId))).Value;

    private async Task<Recipe> ReadOwnRecipeAsync(Caller owner, Guid recipeId) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(owner, recipeId))).Value;

    private static string GetFirstLine(Recipe recipe) => recipe.IngredientGroups[0].Lines[0].Text;

    private async Task<Result<Recipe>> ChangeFlourAsync(
        Caller editor,
        Cookbook cookbook,
        Recipe seen,
        string text,
        RecipeFactsInput? facts = null
    ) =>
        await App.Send<Result<Recipe>>(
            new UpdateSharedRecipe(
                editor,
                cookbook.Id,
                seen.Id,
                seen.Version,
                seen.Title,
                [
                    new IngredientGroupInput(
                        null,
                        [
                            new IngredientLineInput(
                                text,
                                null,
                                null,
                                null,
                                null,
                                null,
                                Id: seen.IngredientGroups[0].Lines[0].Id
                            ),
                        ],
                        seen.IngredientGroups[0].Id
                    ),
                ],
                [
                    new StepGroupInput(
                        null,
                        [new StepInput("Bake it.", seen.StepGroups[0].Steps[0].Id)],
                        seen.StepGroups[0].Id
                    ),
                ],
                facts
            )
        );

    private async Task<IReadOnlyList<RecipeVersionListing>> ListVersionsAsync(
        Caller owner,
        Guid recipeId
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(owner, recipeId)
            )
        ).Value;

    [Test]
    public async Task One_An_editor_changes_an_ingredient_and_both_households_read_the_change()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        var seen = await ReadSharedRecipeAsync(b, cookbook, pie.Id);

        var saved = await ChangeFlourAsync(b, cookbook, seen, "3 cups flour");

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(GetFirstLine(saved.Value)).IsEqualTo("3 cups flour");
        await Assert.That(saved.Value.Version).IsEqualTo(2);
        await Assert.That(saved.Value.Tags).IsEmpty();
        await Assert
            .That(GetFirstLine(await ReadSharedRecipeAsync(b, cookbook, pie.Id)))
            .IsEqualTo("3 cups flour");
        await Assert
            .That(GetFirstLine(await ReadOwnRecipeAsync(a, pie.Id)))
            .IsEqualTo("3 cups flour");
    }

    [Test]
    public async Task Two_The_owners_history_names_the_editor_and_the_owner_can_restore_the_version_before()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        await ChangeFlourAsync(
            b,
            cookbook,
            await ReadSharedRecipeAsync(b, cookbook, pie.Id),
            "3 cups flour"
        );

        var history = await ListVersionsAsync(a, pie.Id);
        var restored = await App.Send<Result<Recipe>>(new RestoreRecipeVersion(a, pie.Id, 1, 2));

        await Assert
            .That(history.Select(v => $"{v.Version} {v.SavedByName}"))
            .IsEquivalentTo(["2 B", "1 A"], CollectionOrdering.Matching);
        await Assert.That(history[0].SavedBy).IsEqualTo(b.AccountId);
        await Assert.That(restored.IsSuccess).IsTrue();
        await Assert
            .That(GetFirstLine(await ReadOwnRecipeAsync(a, pie.Id)))
            .IsEqualTo("2 cups flour");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Three_The_recipe_keeps_its_tags_photo_cook_log_and_web_address(
        bool tagsInTheRequest
    )
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        await App.Send<Result<KungFood.Domain.CookLog.CookLogEntry>>(
            new RecordCookLogEntry(
                a,
                pie.Id,
                new CookLogEntryInput(new DateOnly(2026, 12, 8), 1, 1, null, [])
            )
        );
        await App.Send<Result<RecipePhoto>>(
            new KungFood.Application.RecipePhotos.AddRecipePhoto(
                a,
                pie.Id,
                KungFood.Testing.GeneratedPictures.CreatePng(700, 500)
            )
        );
        await Eventually.MustHoldAsync(
            async () =>
                (await ReadOwnRecipeAsync(a, pie.Id)).Photo is { State: RecipePhotoState.Ready },
            "the photo to be ready"
        );
        var before = await ReadOwnRecipeAsync(a, pie.Id);

        var saved = await ChangeFlourAsync(
            b,
            cookbook,
            await ReadSharedRecipeAsync(b, cookbook, pie.Id),
            "3 cups flour",
            tagsInTheRequest ? new RecipeFactsInput(Tags: ["quick", "vegan"]) : null
        );

        var after = await ReadOwnRecipeAsync(a, pie.Id);
        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(after.Version).IsEqualTo(2);
        await Assert
            .That(after.Tags)
            .IsEquivalentTo(["dessert", "Sunday"], CollectionOrdering.Matching);
        await Assert.That(after.Photo!.Id).IsEqualTo(before.Photo!.Id);
        await Assert.That(after.CookLog!.TimesCooked).IsEqualTo(1);
        await Assert.That(after.Provenance).IsEqualTo(before.Provenance);
        await Assert
            .That(
                (
                    await App.Send<Result<IReadOnlyList<RecipeListing>>>(
                        new ListRecipes(a, Tags: ["dessert"])
                    )
                ).Value.Select(r => r.Id)
            )
            .IsEquivalentTo([pie.Id]);
    }

    [Test]
    public async Task Four_A_save_made_since_the_editor_opened_the_recipe_is_refused_and_stands()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        var seen = await ReadSharedRecipeAsync(b, cookbook, pie.Id);
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(
                a,
                pie.Id,
                1,
                "Apple pie",
                [],
                [],
                new RecipeFactsInput(Tags: ["dessert"])
            )
        );

        var refused = await ChangeFlourAsync(b, cookbook, seen, "3 cups flour");

        await Assert.That(refused.HasError<RecipeVersionConflict>()).IsTrue();
        await Assert.That((await ReadOwnRecipeAsync(a, pie.Id)).Title).IsEqualTo("Apple pie");
        await Assert.That((await ListVersionsAsync(a, pie.Id)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task Five_A_viewer_is_refused_every_change_and_nothing_changes()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, made) = await ShareForEditingAsync(a, b, CookbookShareRole.Viewer, "Soup");
        var recipes = (await App.OpenCookbookAsync(a, cookbook)).Recipes;
        var pie = await ReadOwnRecipeAsync(a, made.Id);
        var order = recipes.Select(r => r.Id).Reverse().ToList();
        var notInCookbook = (await App.MakeRecipe(a, "Salad")).Id;

        var results = new[]
        {
            (await ChangeFlourAsync(b, cookbook, pie, "3 cups flour")).ToResult(),
            await App.Send<Result>(new SetSharedCookbookOrder(b, cookbook.Id, order)),
            await App.Send<Result>(new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, pie.Id)),
            await App.Send<Result>(
                new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, notInCookbook)
            ),
        };

        foreach (var result in results)
            await Assert.That(result.HasError<CookbookReadOnly>()).IsTrue();
        await Assert
            .That((await App.OpenCookbookAsync(a, cookbook)).Recipes.Select(r => r.Id))
            .IsEquivalentTo(recipes.Select(r => r.Id), CollectionOrdering.Matching);
        await Assert.That((await ReadOwnRecipeAsync(a, pie.Id)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Six_A_recipe_outside_the_cookbook_or_a_cookbook_not_shared_is_not_found()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        var outside = await App.MakeRecipe(a, "Secret stew");
        var unshared = await App.MakeCookbook(a, "Private");
        await App.Add(a, unshared, outside);

        var changeOutside = await ChangeFlourAsync(
            b,
            cookbook,
            await ReadOwnRecipeAsync(a, pie.Id) with
            {
                Id = outside.Id,
            },
            "3 cups flour"
        );
        var changeUnshared = await ChangeFlourAsync(
            b,
            unshared,
            await ReadOwnRecipeAsync(a, pie.Id) with
            {
                Id = outside.Id,
            },
            "3 cups flour"
        );
        var orderUnshared = await App.Send<Result>(
            new SetSharedCookbookOrder(b, unshared.Id, [outside.Id])
        );
        var takeOutUnshared = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(b, unshared.Id, outside.Id)
        );
        var takeOutOutside = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, outside.Id)
        );

        await Assert.That(changeOutside.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(changeUnshared.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(orderUnshared.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(takeOutUnshared.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(takeOutOutside.IsSuccess).IsTrue();
        await Assert.That((await ReadOwnRecipeAsync(a, outside.Id)).Version).IsEqualTo(1);
        await Assert.That((await App.OpenCookbookAsync(a, unshared)).Recipes.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Seven_A_role_change_counts_from_the_next_request()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, made) = await ShareForEditingAsync(a, b, CookbookShareRole.Viewer);
        var pie = await ReadOwnRecipeAsync(a, made.Id);
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;

        var asViewer = await ChangeFlourAsync(b, cookbook, pie, "3 cups flour");
        await App.Send<Result>(
            new SetCookbookShareRole(a, cookbook.Id, shareId, CookbookShareRole.Editor)
        );
        var asEditor = await ChangeFlourAsync(
            b,
            cookbook,
            await ReadSharedRecipeAsync(b, cookbook, pie.Id),
            "3 cups flour"
        );
        await App.Send<Result>(
            new SetCookbookShareRole(a, cookbook.Id, shareId, CookbookShareRole.Viewer)
        );
        var backToViewer = await ChangeFlourAsync(
            b,
            cookbook,
            await ReadSharedRecipeAsync(b, cookbook, pie.Id),
            "4 cups flour"
        );

        await Assert.That(asViewer.HasError<CookbookReadOnly>()).IsTrue();
        await Assert.That(asEditor.IsSuccess).IsTrue();
        await Assert.That(backToViewer.HasError<CookbookReadOnly>()).IsTrue();
        await Assert
            .That(GetFirstLine(await ReadOwnRecipeAsync(a, pie.Id)))
            .IsEqualTo("3 cups flour");
        await Assert
            .That((await App.ListSharesAsync(a, cookbook)).Single().Role)
            .IsEqualTo(CookbookShareRole.Viewer);
    }

    [Test]
    public async Task Eight_An_editors_order_and_take_out_show_to_the_owner_who_keeps_the_recipe()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(
            a,
            b,
            CookbookShareRole.Editor,
            "Soup",
            "Bread"
        );
        var ids = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Select(r => r.Id).ToList();
        var mismatch = await App.Send<Result>(
            new SetSharedCookbookOrder(b, cookbook.Id, [.. ids.Take(2)])
        );

        var reversed = ids.AsEnumerable().Reverse().ToList();
        var ordered = await App.Send<Result>(new SetSharedCookbookOrder(b, cookbook.Id, reversed));
        var seenByOwner = (await App.OpenCookbookAsync(a, cookbook))
            .Recipes.Select(r => r.Id)
            .ToList();
        var taken = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, pie.Id)
        );
        var takenTwice = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, pie.Id)
        );

        await Assert.That(mismatch.HasError<CookbookOrderMismatch>()).IsTrue();
        await Assert.That(ordered.IsSuccess).IsTrue();
        await Assert.That(seenByOwner).IsEquivalentTo(reversed, CollectionOrdering.Matching);
        await Assert.That(taken.IsSuccess).IsTrue();
        await Assert.That(takenTwice.IsSuccess).IsTrue();
        await Assert
            .That((await App.OpenCookbookAsync(a, cookbook)).Recipes.Select(r => r.Id))
            .IsEquivalentTo(reversed.Where(id => id != pie.Id), CollectionOrdering.Matching);
        await Assert.That((await ReadOwnRecipeAsync(a, pie.Id)).Title).IsEqualTo("Pie");
        await Assert
            .That(
                (
                    await App.Send<Result<Recipe>>(new GetSharedRecipe(b, cookbook.Id, pie.Id))
                ).HasError<NoSuchRecipe>()
            )
            .IsTrue();
        await Assert
            .That(
                (
                    await App.Send<Result<CookbookListing>>(
                        new UpdateCookbook(b, cookbook.Id, "Mine", null)
                    )
                ).IsFailed
            )
            .IsTrue();
    }

    [Test]
    public async Task Nine_A_save_with_a_fault_names_the_field_as_a_household_own_save_does()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        var seen = await ReadSharedRecipeAsync(b, cookbook, pie.Id);

        var untitled = await App.Send<Result<Recipe>>(
            new UpdateSharedRecipe(b, cookbook.Id, pie.Id, seen.Version, " ", [], [])
        );
        var unversioned = await App.Send<Result<Recipe>>(
            new UpdateSharedRecipe(b, cookbook.Id, pie.Id, null, "Pie", [], [])
        );

        await Assert
            .That(untitled.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("title");
        await Assert
            .That(unversioned.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("version");
        await Assert.That((await ReadOwnRecipeAsync(a, pie.Id)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Ten_A_share_stored_before_roles_existed_is_a_viewers()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "INSERT INTO \"CookbookShares\" (\"HouseholdId\", \"Id\", \"CookbookId\", \"TokenHash\", \"CreatedBy\", \"CreatedAt\", \"SharedWithHouseholdId\", \"AcceptedBy\", \"AcceptedAt\") VALUES (@owner, @id, @cookbook, @hash, @by, now(), @reader, @by2, now())",
            ("owner", a.HouseholdId),
            ("id", Guid.NewGuid()),
            ("cookbook", cookbook.Id),
            ("hash", Guid.NewGuid().ToByteArray()),
            ("by", a.AccountId),
            ("reader", b.HouseholdId),
            ("by2", b.AccountId)
        );

        var read = await App.ReadAsync(b, cookbook);
        var listed = await App.ListSharesAsync(a, cookbook);

        await Assert.That(read.Role).IsEqualTo(CookbookShareRole.Viewer);
        await Assert.That(listed.Single().Role).IsEqualTo(CookbookShareRole.Viewer);
    }

    [Test]
    public async Task Eleven_A_viewer_that_opens_a_link_to_edit_stays_a_viewer_and_the_link_still_works()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var editLink = await App.LinkAsync(a, cookbook, CookbookShareRole.Editor);

        var again = await App.AcceptAsync(b, editLink);
        var other = await App.AcceptAsync(c, editLink);

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert
            .That((await App.ReadAsync(b, cookbook)).Role)
            .IsEqualTo(CookbookShareRole.Viewer);
        await Assert.That(other.IsSuccess).IsTrue();
        await Assert
            .That((await App.ReadAsync(c, cookbook)).Role)
            .IsEqualTo(CookbookShareRole.Editor);
        await Assert
            .That((await App.ListSharesAsync(a, cookbook)).Select(s => s.Role).Order())
            .IsEquivalentTo([CookbookShareRole.Viewer, CookbookShareRole.Editor]);
    }

    [Test]
    public async Task Twelve_A_third_household_cannot_change_a_role_or_the_cookbook()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var (cookbook, pie) = await ShareForEditingAsync(a, b);
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;

        var role = await App.Send<Result>(
            new SetCookbookShareRole(c, cookbook.Id, shareId, CookbookShareRole.Editor)
        );
        var ownerRole = await App.Send<Result>(
            new SetCookbookShareRole(a, cookbook.Id, Guid.NewGuid(), CookbookShareRole.Viewer)
        );
        var change = await ChangeFlourAsync(
            c,
            cookbook,
            await ReadOwnRecipeAsync(a, pie.Id),
            "3 cups flour"
        );
        var order = await App.Send<Result>(new SetSharedCookbookOrder(c, cookbook.Id, [pie.Id]));
        var takeOut = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(c, cookbook.Id, pie.Id)
        );

        await Assert.That(role.HasError<NoSuchCookbookShare>()).IsTrue();
        await Assert.That(ownerRole.HasError<NoSuchCookbookShare>()).IsTrue();
        await Assert.That(change.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(order.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(takeOut.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That((await App.ListSharesAsync(a, cookbook)).Single().Role)
            .IsEqualTo(CookbookShareRole.Editor);
        await Assert.That((await ReadOwnRecipeAsync(a, pie.Id)).Version).IsEqualTo(1);
    }
}
