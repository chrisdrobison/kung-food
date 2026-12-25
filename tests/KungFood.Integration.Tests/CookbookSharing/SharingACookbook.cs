using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.CookLog;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Eaters;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.CookbookSharing;

/// <summary>Household A sharing a cookbook with B (issue 364); C is a stranger.</summary>
public class SharingACookbook
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Result<Recipe>> ReadRecipe(
        KungFood.Domain.Households.Caller reader,
        Cookbook cookbook,
        Recipe recipe
    ) => await App.Send<Result<Recipe>>(new GetSharedRecipe(reader, cookbook.Id, recipe.Id));

    [Test]
    public async Task One_Another_household_reads_the_recipes_in_the_owners_order_and_each_one()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie", "Soup", "Bread");
        var order = (await App.OpenCookbookAsync(a, cookbook))
            .Recipes.Select(r => r.Id)
            .Reverse()
            .ToList();
        await App.Send<Result>(new SetCookbookOrder(a, cookbook.Id, order));

        var read = await App.ReadAsync(b, cookbook);
        var listed = await App.Send<IReadOnlyList<SharedCookbookListing>>(
            new ListSharedCookbooks(b)
        );

        await Assert
            .That(read.Recipes.Select(r => r.Id))
            .IsEquivalentTo(order, CollectionOrdering.Matching);
        await Assert.That(read.HouseholdName).IsEqualTo("A");
        await Assert
            .That(listed.Select(c => (c.Id, c.RecipeCount, c.HouseholdName)))
            .IsEquivalentTo([(cookbook.Id, 3, "A")]);
        foreach (var id in order)
            await Assert
                .That(
                    (
                        await App.Send<Result<Recipe>>(new GetSharedRecipe(b, cookbook.Id, id))
                    ).IsSuccess
                )
                .IsTrue();
    }

    [Test]
    public async Task Two_Changes_the_owner_makes_show_at_the_next_read()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie", "Soup");
        var pie = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single(r => r.Title == "Pie");
        var soup = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single(r =>
            r.Title == "Soup"
        );

        await App.Send<Result<Recipe>>(new UpdateRecipe(a, pie.Id, 1, "Apple pie", [], []));
        await App.Add(a, cookbook, await App.MakeRecipe(a, "Salad"));
        await App.Send<Result>(new RemoveRecipeFromCookbook(a, cookbook.Id, soup.Id));

        await Assert
            .That((await App.ReadAsync(b, cookbook)).Recipes.Select(r => r.Title))
            .IsEquivalentTo(["Apple pie", "Salad"], CollectionOrdering.Matching);
        await Assert
            .That(
                (
                    await ReadRecipe(b, cookbook, new Recipe(soup.Id, "", [], [], Noon, Noon, 1))
                ).HasError<NoSuchRecipe>()
            )
            .IsTrue();
    }

    [Test]
    public async Task Three_A_recipe_outside_the_cookbook_is_not_found_through_it()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var outside = await App.MakeRecipe(a, "Secret stew");

        var read = await ReadRecipe(b, cookbook, outside);
        var photo = await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetSharedRecipePhotoImage(b, cookbook.Id, outside.Id, "320.avif")
        );

        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(photo.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Four_The_reader_gets_the_address_of_the_page_and_nothing_about_cooking_tags_or_the_import()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var provenance = new RecipeProvenance(
            new Uri("https://example.com/pancakes"),
            ExtractionSource.AssistantSaved,
            null,
            Noon,
            1,
            AiModel: "some-model",
            AssistantTokenName: "My assistant",
            AssistantTokenId: Guid.NewGuid()
        );
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pancakes",
                    [],
                    [],
                    Facts: new RecipeFactsInput(Tags: ["breakfast"]),
                    Provenance: provenance
                )
            )
        ).Value;
        await App.Add(a, cookbook, recipe);
        await App.Send<Result<KungFood.Domain.CookLog.CookLogEntry>>(
            new RecordCookLogEntry(
                a,
                recipe.Id,
                new CookLogEntryInput(new DateOnly(2026, 12, 8), 1, 1, null, [])
            )
        );
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook));

        var read = (await ReadRecipe(b, cookbook, recipe)).Value;
        var listed = (await App.ReadAsync(b, cookbook)).Recipes.Single();

        await Assert
            .That(read.Provenance!.SourceUrl!.AbsoluteUri)
            .IsEqualTo("https://example.com/pancakes");
        await Assert.That(read.Provenance.AssistantTokenName).IsNull();
        await Assert.That(read.Tags).IsEmpty();
        await Assert.That(read.CookLog).IsNull();
        await Assert.That(listed.Tags).IsNull();
        await Assert.That(listed.LastCookedOn).IsNull();
    }

    [Test]
    public async Task Five_Foods_are_named_for_the_eaters_of_the_household_that_reads()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Satay leeks",
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                new IngredientLineInput(
                                    "2 tbsp peanut",
                                    2,
                                    1,
                                    "tbsp",
                                    "peanut",
                                    null
                                ),
                                new IngredientLineInput("1 leek", 1, 1, null, "leek", null),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;
        await App.Add(a, cookbook, recipe);
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook));
        var theirs = (await App.Send<Result<Eater>>(new AddEater(a, "Ash", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(a, theirs.Id, [new("leek", FoodExclusionKind.Avoids)])
        );
        var ours = (await App.Send<Result<Eater>>(new AddEater(b, "Robin", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(b, ours.Id, [new("peanut", FoodExclusionKind.Allergy)])
        );

        var read = (await ReadRecipe(b, cookbook, recipe)).Value;

        await Assert.That(read.FoodConflicts!.Select(c => c.FoodId)).IsEquivalentTo(["peanut"]);
        await Assert.That(read.FoodConflicts!.Select(c => c.EaterName)).IsEquivalentTo(["Robin"]);
    }

    [Test]
    public async Task Six_A_link_that_was_used_withdrawn_or_old_is_refused_with_the_same_words()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var used = await App.LinkAsync(a, cookbook);
        await App.AcceptAsync(b, used);
        var withdrawn = await App.LinkAsync(a, cookbook);
        var withdrawnId = (await App.ListSharesAsync(a, cookbook))
            .Single(s => s.HouseholdName is null)
            .Id;
        await App.Send<Result>(new EndCookbookShare(a, cookbook.Id, withdrawnId));
        var old = await App.LinkAsync(a, cookbook);
        App.Clock.Set(Noon.AddDays(7).AddSeconds(1));

        var refusals = new[]
        {
            await App.AcceptAsync(c, used),
            await App.AcceptAsync(c, withdrawn),
            await App.AcceptAsync(c, old),
            await App.AcceptAsync(c, "not a token"),
            await App.AcceptAsync(c, null!),
        };

        foreach (var refused in refusals)
            await Assert.That(refused.Errors.Single()).IsTypeOf<CookbookShareNotUsable>();
        App.Clock.Set(Noon);
    }

    [Test]
    public async Task Seven_Two_households_accepting_one_link_at_once_leave_one_with_the_cookbook()
    {
        var a = await App.CreateHouseholdAsync();
        var readers = new[]
        {
            await App.CreateHouseholdAsync(),
            await App.CreateHouseholdAsync(),
            await App.CreateHouseholdAsync(),
            await App.CreateHouseholdAsync(),
        };
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var token = await App.LinkAsync(a, cookbook);

        var results = await Task.WhenAll(readers.Select(r => App.AcceptAsync(r, token)));

        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert
            .That(results.Count(r => r.HasError<CookbookShareNotUsable>()))
            .IsEqualTo(readers.Length - 1);
        await Assert
            .That((await App.ListSharesAsync(a, cookbook)).Count(s => s.HouseholdName is not null))
            .IsEqualTo(1);
    }

    [Test]
    public async Task Seven_Two_links_of_one_cookbook_accepted_at_once_by_one_household_give_it_once()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var first = await App.LinkAsync(a, cookbook);
        var second = await App.LinkAsync(a, cookbook);

        var results = await Task.WhenAll(App.AcceptAsync(b, first), App.AcceptAsync(b, second));

        await Assert.That(results.All(r => r.IsSuccess)).IsTrue();
        var shares = await App.ListSharesAsync(a, cookbook);
        await Assert.That(shares.Count(s => s.HouseholdName is not null)).IsEqualTo(1);
        await Assert.That(shares.Count(s => s.HouseholdName is null)).IsEqualTo(1);
    }

    [Test]
    public async Task Eight_The_household_that_has_the_cookbook_is_told_so_and_the_link_still_works_for_another()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var token = await App.LinkAsync(a, cookbook);

        var own = await App.AcceptAsync(a, token);
        var theirs = await App.AcceptAsync(b, token);

        await Assert.That(own.Errors.Single()).IsTypeOf<CookbookAlreadyYours>();
        await Assert.That(theirs.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Eight_A_household_that_already_reads_the_cookbook_gets_it_again_and_the_link_is_not_used()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights");
        var token = await App.LinkAsync(a, cookbook);

        var again = await App.AcceptAsync(b, token);
        var other = await App.AcceptAsync(c, token);

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(again.Value.Id).IsEqualTo(cookbook.Id);
        await Assert.That(other.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Eight_The_household_that_used_a_link_gets_the_cookbook_again_with_its_share_unchanged()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var token = await App.LinkAsync(a, cookbook);
        await App.AcceptAsync(b, token);
        var before = (await App.ListSharesAsync(a, cookbook)).Single();
        App.Clock.Set(Noon.AddDays(8));

        var again = await App.AcceptAsync(b, token);

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(again.Value.Id).IsEqualTo(cookbook.Id);
        await Assert.That((await App.ListSharesAsync(a, cookbook)).Single()).IsEqualTo(before);
        App.Clock.Set(Noon);
    }

    [Test]
    public async Task Nine_When_the_owner_stops_sharing_or_deletes_the_cookbook_it_is_not_found_and_not_listed()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var stopped = await App.ShareCookbookAsync(a, b, "Stopped", "Pie");
        await App.AcceptAsync(c, await App.LinkAsync(a, stopped));
        var deleted = await App.ShareCookbookAsync(a, b, "Deleted", "Soup");
        var shareId = (await App.ListSharesAsync(a, stopped))
            .Single(s => s.HouseholdName == "B")
            .Id;

        await App.Send<Result>(new EndCookbookShare(a, stopped.Id, shareId));
        await App.Send<Result>(new DeleteCookbook(a, deleted.Id));

        await Assert
            .That(
                (
                    await App.Send<Result<SharedCookbookContents>>(
                        new GetSharedCookbook(b, stopped.Id)
                    )
                ).HasError<NoSuchCookbook>()
            )
            .IsTrue();
        await Assert
            .That(
                (
                    await App.Send<Result<SharedCookbookContents>>(
                        new GetSharedCookbook(b, deleted.Id)
                    )
                ).HasError<NoSuchCookbook>()
            )
            .IsTrue();
        await Assert
            .That(await App.Send<IReadOnlyList<SharedCookbookListing>>(new ListSharedCookbooks(b)))
            .IsEmpty();
        await Assert
            .That(
                (
                    await App.Send<IReadOnlyList<SharedCookbookListing>>(new ListSharedCookbooks(c))
                ).Select(x => x.Id)
            )
            .IsEquivalentTo([stopped.Id]);
    }

    [Test]
    public async Task Ten_When_the_reader_removes_the_cookbook_the_owner_no_longer_lists_it_and_the_cookbook_is_unchanged()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var open = await App.LinkAsync(a, cookbook);
        await Assert.That((await App.ListSharesAsync(a, cookbook)).Count).IsEqualTo(2);

        var left = await App.Send<Result>(new LeaveSharedCookbook(b, cookbook.Id));
        var leftAgain = await App.Send<Result>(new LeaveSharedCookbook(b, cookbook.Id));

        await Assert.That(left.IsSuccess).IsTrue();
        await Assert.That(leftAgain.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That((await App.ListSharesAsync(a, cookbook)).Select(s => s.HouseholdName))
            .IsEquivalentTo([(string?)null]);
        await Assert
            .That((await App.OpenCookbookAsync(a, cookbook)).Recipes.Select(r => r.Title))
            .IsEquivalentTo(["Pie"]);
        await Assert.That((await App.AcceptAsync(b, open)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task Eleven_A_third_household_reads_nothing_and_cannot_see_or_end_the_shares()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var recipe = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single();
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;

        var refusals = new[]
        {
            (
                await App.Send<Result<SharedCookbookContents>>(
                    new GetSharedCookbook(c, cookbook.Id)
                )
            ).ToResult(),
            (
                await App.Send<Result<Recipe>>(new GetSharedRecipe(c, cookbook.Id, recipe.Id))
            ).ToResult(),
            (
                await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
                    new GetSharedRecipePhotoImage(c, cookbook.Id, recipe.Id, "320.avif")
                )
            ).ToResult(),
            await App.Send<Result>(new LeaveSharedCookbook(c, cookbook.Id)),
            (
                await App.Send<
                    Result<IReadOnlyList<KungFood.Domain.CookbookSharing.CookbookShareListing>>
                >(new ListCookbookShares(c, cookbook.Id))
            ).ToResult(),
            (
                await App.Send<Result<KungFood.Domain.CookbookSharing.IssuedCookbookShare>>(
                    new CreateCookbookShare(c, cookbook.Id)
                )
            ).ToResult(),
        };
        var ended = await App.Send<Result>(new EndCookbookShare(c, cookbook.Id, shareId));

        foreach (var refused in refusals)
            await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(ended.HasError<NoSuchCookbookShare>()).IsTrue();
        await Assert
            .That(await App.Send<IReadOnlyList<SharedCookbookListing>>(new ListSharedCookbooks(c)))
            .IsEmpty();
        await Assert.That((await App.ReadAsync(b, cookbook)).Recipes.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Twelve_The_reading_household_cannot_change_the_cookbook_or_its_recipes()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var pie = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single();

        var results = new[]
        {
            (
                await App.Send<Result<CookbookListing>>(
                    new UpdateCookbook(b, cookbook.Id, "Mine", null)
                )
            ).ToResult(),
            await App.Send<Result>(new DeleteCookbook(b, cookbook.Id)),
            await App.Send<Result>(new RemoveRecipeFromCookbook(b, cookbook.Id, pie.Id)),
            (
                await App.Send<Result<Recipe>>(new UpdateRecipe(b, pie.Id, 1, "Mine", [], []))
            ).ToResult(),
        };

        foreach (var result in results)
            await Assert.That(result.IsFailed).IsTrue();
        var still = await App.OpenCookbookAsync(a, cookbook);
        await Assert.That(still.Cookbook.Name).IsEqualTo("Weeknights");
        await Assert.That(still.Recipes.Select(r => r.Title)).IsEquivalentTo(["Pie"]);
    }

    [Test]
    public async Task Only_the_household_that_reads_can_see_a_photo_of_a_shared_recipe()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var pie = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single();
        await App.Send<Result<KungFood.Domain.RecipePhotos.RecipePhoto>>(
            new KungFood.Application.RecipePhotos.AddRecipePhoto(
                a,
                pie.Id,
                KungFood.Testing.GeneratedPictures.CreatePng(700, 500)
            )
        );
        await Eventually.MustHoldAsync(
            async () =>
                (await App.Send<Result<Recipe>>(new GetRecipe(a, pie.Id))).Value.Photo
                    is { State: KungFood.Domain.RecipePhotos.RecipePhotoState.Ready },
            "the photo to be ready"
        );

        var seen = await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetSharedRecipePhotoImage(b, cookbook.Id, pie.Id, "320.avif")
        );
        var refused = await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetSharedRecipePhotoImage(c, cookbook.Id, pie.Id, "320.avif")
        );
        var recipe = (
            await ReadRecipe(b, cookbook, new Recipe(pie.Id, "", [], [], Noon, Noon, 1))
        ).Value;

        await Assert.That(seen.IsSuccess).IsTrue();
        await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That(recipe.Photo!.State)
            .IsEqualTo(KungFood.Domain.RecipePhotos.RecipePhotoState.Ready);
    }
}
