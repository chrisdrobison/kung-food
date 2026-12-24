using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.CookLog;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookLog;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.CookLog;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class ShowingCookbooksAsCovers
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<CookbookListing> ReadListedAsync(Caller who, Cookbook cookbook) =>
        (await App.ListCookbooksAsync(who)).Single(c => c.Id == cookbook.Id);

    private Task<Result> SetCoverAsync(Caller who, Guid cookbookId, Guid? recipeId) =>
        App.Send<Result>(new SetCookbookCover(who, cookbookId, recipeId));

    private async Task AddReadyPhotoAsync(Caller who, Recipe recipe)
    {
        await App.Send<Result<RecipePhoto>>(
            new AddRecipePhoto(who, recipe.Id, GeneratedPictures.CreatePng(64, 48))
        );
        await Eventually.MustHoldAsync(
            async () =>
                (await App.Send<Result<Recipe>>(new GetRecipe(who, recipe.Id))).Value.Photo
                    is { State: RecipePhotoState.Ready },
            "the photo to be ready"
        );
    }

    private Task<bool> AddProcessingPhotoAsync(Caller who, Recipe recipe) =>
        App.UsePortAsync<IRecipePhotoRepository, bool>(async photos =>
        {
            await photos.ReplaceAsync(
                who.HouseholdId,
                new RecipePhoto(
                    Guid.CreateVersion7(),
                    recipe.Id,
                    new(Guid.NewGuid()),
                    ImageFormat.Png,
                    64,
                    48,
                    RecipePhotoState.Processing,
                    who.AccountId,
                    DateTimeOffset.UnixEpoch
                )
            );
            return true;
        });

    [Test]
    public async Task Each_new_cookbook_gets_the_colour_the_households_cookbooks_use_least()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        await App.MakeCookbook(lee, "Theirs");

        var made = new List<Cookbook>();
        foreach (var name in new[] { "A", "B", "C", "D", "E", "F", "G" })
            made.Add(await App.MakeCookbook(sam, name));

        await Assert
            .That(made.Select(c => c.Colour))
            .IsEquivalentTo(
                [.. Enum.GetValues<CookbookColour>(), CookbookColour.Green],
                CollectionOrdering.Matching
            );
        await Assert
            .That((await ReadListedAsync(sam, made[2])).Colour)
            .IsEqualTo(CookbookColour.Saffron);
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, made[1])).Colour)
            .IsEqualTo(CookbookColour.Rust);
    }

    [Test]
    public async Task A_change_without_a_colour_keeps_it_and_answers_the_cookbook_as_the_list_shows_it()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(sam, lee, "Weeknights", "Pie");

        var coloured = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, cookbook.Id, "Weeknights", null, CookbookColour.Plum)
        );
        var renamed = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, cookbook.Id, "Suppers", "Fast")
        );

        await Assert.That(coloured.Value.Colour).IsEqualTo(CookbookColour.Plum);
        await Assert.That(renamed.Value.Colour).IsEqualTo(CookbookColour.Plum);
        await Assert.That(renamed.Value.Name).IsEqualTo("Suppers");
        await Assert.That(renamed.Value.RecipeCount).IsEqualTo(1);
        await Assert.That(renamed.Value.Cover!.Title).IsEqualTo("Pie");
        await Assert.That(renamed.Value.SharedWith.Count).IsEqualTo(1);
        await Assert
            .That((await ReadListedAsync(sam, cookbook)).Colour)
            .IsEqualTo(CookbookColour.Plum);
    }

    [Test]
    public async Task The_cover_is_the_chosen_recipe_while_it_is_in_the_cookbook_and_else_the_first_with_a_ready_photo()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        await Assert.That((await ReadListedAsync(sam, cookbook)).Cover).IsNull();
        var bare = await App.MakeRecipe(sam, "Bare");
        var pending = await App.MakeRecipe(sam, "Pending");
        var pictured = await App.MakeRecipe(sam, "Pictured");
        var chosen = await App.MakeRecipe(sam, "Chosen");
        foreach (var recipe in new[] { bare, pending })
            await App.Add(sam, cookbook, recipe);
        await AddProcessingPhotoAsync(sam, pending);

        var withNoReadyPhoto = (await ReadListedAsync(sam, cookbook)).Cover!;
        await App.Add(sam, cookbook, pictured);
        await App.Add(sam, cookbook, chosen);
        await AddReadyPhotoAsync(sam, pictured);
        var automatic = (await ReadListedAsync(sam, cookbook)).Cover!;
        var set = await SetCoverAsync(sam, cookbook.Id, chosen.Id);
        var picked = (await ReadListedAsync(sam, cookbook)).Cover!;
        await App.Send<Result>(new RemoveRecipeFromCookbook(sam, cookbook.Id, chosen.Id));
        var takenOut = (await ReadListedAsync(sam, cookbook)).Cover!;
        await App.Add(sam, cookbook, chosen);
        var putBack = (await ReadListedAsync(sam, cookbook)).Cover!;
        await SetCoverAsync(sam, cookbook.Id, null);
        var cleared = (await ReadListedAsync(sam, cookbook)).Cover!;

        await Assert
            .That(withNoReadyPhoto)
            .IsEqualTo(new CookbookCover(bare.Id, "Bare", null, false));
        await Assert.That((automatic.RecipeId, automatic.Chosen)).IsEqualTo((pictured.Id, false));
        await Assert.That(automatic.Photo!.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(set.IsSuccess).IsTrue();
        await Assert.That(picked).IsEqualTo(new CookbookCover(chosen.Id, "Chosen", null, true));
        await Assert.That(takenOut.RecipeId).IsEqualTo(pictured.Id);
        await Assert.That((putBack.RecipeId, putBack.Chosen)).IsEqualTo((chosen.Id, true));
        await Assert.That((cleared.RecipeId, cleared.Chosen)).IsEqualTo((pictured.Id, false));
    }

    [Test]
    public async Task A_cover_from_outside_the_cookbook_or_for_another_households_cookbook_is_refused_as_unknown()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(sam, lee, "Weeknights", "Pie");
        var outside = await App.MakeRecipe(sam, "Outside");
        var theirs = await App.MakeRecipe(lee, "Theirs");
        var pie = (await App.GetStoredCookbookAsync(sam, cookbook)).RecipeIds[0];

        var notInIt = await SetCoverAsync(sam, cookbook.Id, outside.Id);
        var otherHouseholds = await SetCoverAsync(sam, cookbook.Id, theirs.Id);
        var byReader = await SetCoverAsync(lee, cookbook.Id, pie);

        await Assert.That(notInIt.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(otherHouseholds.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(byReader.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That((await ReadListedAsync(sam, cookbook)).Cover!.Chosen).IsFalse();
    }

    [Test]
    public async Task The_list_names_the_households_that_have_accepted_each_cookbook_and_no_unused_link()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        var (kim, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(sam, lee, "Weeknights");
        var alone = await App.MakeCookbook(sam, "Alone");
        await App.AcceptAsync(kim, await App.LinkAsync(sam, cookbook));
        await App.LinkAsync(sam, cookbook);
        var shares = await App.ListSharesAsync(sam, cookbook);
        var names = shares.Where(s => s.HouseholdName is not null).Select(s => s.HouseholdName!);

        var both = (await ReadListedAsync(sam, cookbook)).SharedWith;
        await App.Send<Result>(new LeaveSharedCookbook(lee, cookbook.Id));
        var one = (await ReadListedAsync(sam, cookbook)).SharedWith;

        await Assert.That(both.Count).IsEqualTo(2);
        await Assert.That(both).IsEquivalentTo(names, CollectionOrdering.Matching);
        await Assert.That(one.Count).IsEqualTo(1);
        await Assert.That((await ReadListedAsync(sam, alone)).SharedWith).IsEmpty();
    }

    [Test]
    public async Task A_cookbooks_recipes_say_when_each_was_last_cooked_and_what_each_person_thought()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(CookLogScenes.Noon);
        var eater = await App.AddEater(sam, "Kim");
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var cooked = await App.MakeRecipe(sam, "Cooked");
        var never = await App.MakeRecipe(sam, "Never");
        await App.Add(sam, cookbook, cooked);
        await App.Add(sam, cookbook, never);
        await App.RecordSuccessfullyAsync(
            sam,
            cooked,
            CookLogScenes.CreateCookLogDraft(
                verdicts: CookLogScenes.CreateVerdictDraft(eater.Id, Verdict.Liked)
            )
        );

        var recipes = (await App.OpenCookbookAsync(sam, cookbook)).Recipes;

        await Assert.That(recipes[0].LastCookedOn).IsEqualTo(CookLogScenes.Today);
        await Assert
            .That(recipes[0].Verdicts!.Select(v => (v.EaterName, v.Verdict)))
            .IsEquivalentTo([("Kim", Verdict.Liked)]);
        await Assert.That(recipes[1].LastCookedOn).IsNull();
        await Assert.That(recipes[1].Verdicts).IsNull();
        await Assert.That(recipes[0].CookbookIds).IsNull();
    }
}
