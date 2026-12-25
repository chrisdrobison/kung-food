using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The sharing endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What sharing does is
/// tested on Postgres, in KungFood.Integration.Tests/CookbookSharing.
/// </summary>
public class CookbookSharingOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid CookbookId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid ShareId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}";
    private static readonly string Shares = $"{Root}/cookbooks/{CookbookId}/shares";
    private static readonly string Shared = $"{Root}/shared-cookbooks";

    [Test]
    public async Task Listing_the_shares_is_a_200_where_each_item_has_only_the_members_it_has()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListCookbookShares>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<CookbookShareListing>>([
                    new CookbookShareListing(
                        ShareId,
                        Day,
                        CookbookShareRole.Editor,
                        "Alex's",
                        Day.AddDays(1),
                        null
                    ),
                    new CookbookShareListing(
                        Guid.Empty,
                        Day,
                        CookbookShareRole.Viewer,
                        null,
                        null,
                        Day.AddDays(7)
                    ),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(Shares);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(items[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "createdAt", "role", "householdName", "acceptedAt"]);
        await Assert
            .That(items[1].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "createdAt", "role", "expiresAt"]);
        await Assert.That(items[0].GetProperty("role").GetString()).IsEqualTo("Editor");
        await Assert.That(items[1].GetProperty("role").GetString()).IsEqualTo("Viewer");
    }

    [Test]
    public async Task Making_a_link_is_a_201_with_the_token_and_when_it_ends()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateCookbookShare>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.Role == CookbookShareRole.Editor
            )
            .RespondWith(
                Result.Ok(
                    new IssuedCookbookShare(
                        new CookbookShare(
                            ShareId,
                            CookbookId,
                            Sam,
                            Day,
                            Day.AddDays(7),
                            CookbookShareRole.Editor
                        ),
                        "token"
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Shares, new { role = "Editor" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(created.GetProperty("id").GetGuid()).IsEqualTo(ShareId);
        await Assert.That(created.GetProperty("token").GetString()).IsEqualTo("token");
        await Assert
            .That(created.GetProperty("expiresAt").GetDateTimeOffset())
            .IsEqualTo(Day.AddDays(7));
    }

    [Test]
    public async Task Ending_a_share_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<EndCookbookShare>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.ShareId == ShareId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Shares}/{ShareId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Accepting_a_link_sends_the_token_on_and_is_a_200_of_the_cookbook_as_a_list_shows_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AcceptCookbookShare>(c =>
                c.Caller.HouseholdId == Household && c.Token == "abc"
            )
            .RespondWith(
                Result.Ok(new SharedCookbookListing(CookbookId, "Weeknights", null, 2, "Alex's"))
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Shared}/accept", new { token = "abc" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{CookbookId}}","name":"Weeknights","recipeCount":2,"householdName":"Alex's","colour":"Green"}"""
            );
    }

    [Test]
    public async Task Listing_the_shared_cookbooks_is_a_200()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListSharedCookbooks>(q => q.Caller.HouseholdId == Household)
            .RespondWith<IReadOnlyList<SharedCookbookListing>>([
                new SharedCookbookListing(CookbookId, "Weeknights", "Fast", 2, "Alex's")
                {
                    Colour = CookbookColour.Cream,
                    Cover = new CookbookCover(RecipeId, "Chili", null, false),
                },
            ]);

        var response = await site.CreateClient(Sam).GetAsync(Shared);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$$"""[{"id":"{{{CookbookId}}}","name":"Weeknights","recipeCount":2,"householdName":"Alex's","colour":"Cream","description":"Fast","cover":{"recipeId":"{{{RecipeId}}}","title":"Chili","chosen":false}}]"""
            );
    }

    [Test]
    public async Task Reading_a_shared_cookbook_is_a_200_of_its_recipes_in_order_and_its_sections_empty_ones_too()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var beans = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetSharedCookbook>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok(
                    new SharedCookbookContents(
                        CookbookId,
                        "Weeknights",
                        null,
                        "Alex's",
                        CookbookShareRole.Editor,
                        [
                            new RecipeListing(RecipeId, "Chili", Day),
                            new RecipeListing(beans, "Beans", Day),
                        ],
                        [
                            new CookbookSection(
                                Guid.Parse("00000000-0000-0000-0000-0000000000a1"),
                                "Soups",
                                [beans]
                            ),
                            new CookbookSection(
                                Guid.Parse("00000000-0000-0000-0000-0000000000a2"),
                                "Bakes",
                                []
                            ),
                        ],
                        CookbookColour.Cream,
                        null,
                        new Dictionary<Guid, SharedRecipeMarks>
                        {
                            [RecipeId] = new(false, 0, [], null),
                            [beans] = new(false, 0, [], null),
                        }
                    )
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Shared}/{CookbookId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("householdName").GetString()).IsEqualTo("Alex's");
        await Assert.That(read.GetProperty("role").GetString()).IsEqualTo("Editor");
        await Assert
            .That(
                read.GetProperty("recipes")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("id").GetGuid())
            )
            .IsEquivalentTo([RecipeId, beans], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        var sections = read.GetProperty("sections");
        await Assert
            .That(sections.EnumerateArray().Select(x => x.GetProperty("name").GetString()!))
            .IsEquivalentTo(["Soups", "Bakes"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert
            .That(sections[0].GetProperty("recipeIds").EnumerateArray().Select(x => x.GetGuid()))
            .IsEquivalentTo([beans]);
        await Assert.That(sections[1].GetProperty("recipeIds").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task A_shared_cookbook_says_its_colour_and_cover_and_what_each_recipe_is_to_the_reader()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var beans = Guid.NewGuid();
        var copy = Guid.NewGuid();
        var eater = Guid.NewGuid();
        var line = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetSharedCookbook>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok(
                    new SharedCookbookContents(
                        CookbookId,
                        "Weeknights",
                        null,
                        "Alex's",
                        CookbookShareRole.Viewer,
                        [
                            new RecipeListing(RecipeId, "Chili", Day),
                            new RecipeListing(beans, "Beans", Day),
                        ],
                        [],
                        CookbookColour.Rust,
                        new CookbookCover(RecipeId, "Chili", null, false),
                        new Dictionary<Guid, SharedRecipeMarks>
                        {
                            [RecipeId] = new(
                                true,
                                2,
                                [
                                    new RecipeFoodConflict(
                                        eater,
                                        "Robin",
                                        "cilantro",
                                        "Cilantro",
                                        FoodExclusionKind.Allergy,
                                        [line]
                                    ),
                                ],
                                copy
                            ),
                            [beans] = new(false, 0, [], null),
                        }
                    )
                )
            );

        var body = await site.CreateClient(Sam).GetStringAsync($"{Shared}/{CookbookId}");

        var read = JsonDocument.Parse(body).RootElement;
        await Assert.That(read.GetProperty("colour").GetString()).IsEqualTo("Rust");
        await Assert
            .That(read.GetProperty("cover").GetProperty("recipeId").GetGuid())
            .IsEqualTo(RecipeId);
        var marks = read.GetProperty("recipes")[0].GetProperty("shared");
        await Assert
            .That(marks.GetRawText())
            .IsEqualTo(
                $$$"""{"isNew":true,"commentCount":2,"foodConflicts":[{"eaterId":"{{{eater}}}","eaterName":"Robin","food":"cilantro","foodName":"Cilantro","kind":"Allergy","lineIds":["{{{line}}}"]}],"savedAs":"{{{copy}}}"}"""
            );
        await Assert
            .That(read.GetProperty("recipes")[1].GetProperty("shared").GetRawText())
            .IsEqualTo("""{"isNew":false,"commentCount":0,"foodConflicts":[]}""");
    }

    [Test]
    public async Task Removing_a_shared_cookbook_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<LeaveSharedCookbook>(c =>
                c.Caller.HouseholdId == Household && c.CookbookId == CookbookId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Shared}/{CookbookId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Reading_a_shared_recipe_is_a_200_of_the_recipe()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetSharedRecipe>(q =>
                q.Caller.HouseholdId == Household
                && q.CookbookId == CookbookId
                && q.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok(new Recipe(RecipeId, "Chili", [], [], Day, Day, 2)));

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Shared}/{CookbookId}/recipes/{RecipeId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("title").GetString()).IsEqualTo("Chili");
    }

    [Test]
    [Arguments("Viewer", CookbookShareRole.Viewer)]
    [Arguments("Commenter", CookbookShareRole.Commenter)]
    [Arguments("Editor", CookbookShareRole.Editor)]
    public async Task Changing_a_role_is_a_204_of_the_role_named(
        string role,
        CookbookShareRole expected
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetCookbookShareRole>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.ShareId == ShareId
                && c.Role == expected
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Shares}/{ShareId}", new { role });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments("PUT", "{\"role\":\"Boss\"}")]
    [Arguments("POST", "{\"role\":\"Boss\"}")]
    [Arguments("PUT", "{}")]
    [Arguments("POST", "{}")]
    public async Task A_role_that_is_missing_or_not_one_of_the_three_is_a_400_and_asks_nothing_of_the_bus(
        string method,
        string body
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .SendAsync(
                new HttpRequestMessage(
                    new HttpMethod(method),
                    method == "PUT" ? $"{Shares}/{ShareId}" : Shares
                )
                {
                    Content = new StringContent(
                        body,
                        System.Text.Encoding.UTF8,
                        "application/json"
                    ),
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Saving_a_shared_recipe_is_a_200_of_the_recipe()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateSharedRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
                && c.Version == 1
                && c.Title == "Chili"
            )
            .RespondWith(Result.Ok(new Recipe(RecipeId, "Chili", [], [], Day, Day, 2)));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Shared}/{CookbookId}/recipes/{RecipeId}",
                new { version = 1, title = "Chili" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(saved.GetProperty("version").GetInt32()).IsEqualTo(2);
    }

    [Test]
    public async Task Saving_a_copy_is_a_201_of_the_new_recipe_with_its_address_and_where_it_came_from()
    {
        var copyId = Guid.NewGuid();
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SaveCopyOfSharedRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok(
                    new Recipe(copyId, "Chili", [], [], Day, Day, 1)
                    {
                        CopiedFrom = new CopiedFrom(
                            "Casey Cook's household",
                            CookbookId,
                            RecipeId,
                            4,
                            Day
                        ),
                    }
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Shared}/{CookbookId}/recipes/{RecipeId}/copy", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(response.Headers.Location!.AbsolutePath)
            .IsEqualTo($"{Root}/recipes/{copyId}");
        var copy = await response.Content.ReadFromJsonAsync<JsonElement>();
        var from = copy.GetProperty("copiedFrom");
        await Assert
            .That(from.GetProperty("householdName").GetString())
            .IsEqualTo("Casey Cook's household");
        await Assert.That(from.GetProperty("cookbookId").GetGuid()).IsEqualTo(CookbookId);
        await Assert.That(from.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(from.GetProperty("copiedAt").GetDateTimeOffset()).IsEqualTo(Day);
        await Assert.That(from.TryGetProperty("version", out _)).IsFalse();
    }

    [Test]
    public async Task Taking_a_recipe_out_of_a_shared_cookbook_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TakeRecipeOutOfSharedCookbook>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .DeleteAsync($"{Shared}/{CookbookId}/recipes/{RecipeId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Ordering_a_shared_cookbook_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (other, soups) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<SetSharedCookbookOrder>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeIds.SequenceEqual(new[] { other })
                && c.Sections.Count == 1
                && c.Sections[0].Id == soups
                && c.Sections[0].RecipeIds.SequenceEqual(new[] { RecipeId })
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Shared}/{CookbookId}/order",
                new
                {
                    recipeIds = new[] { other },
                    sections = new[] { new { id = soups, recipeIds = new[] { RecipeId } } },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_shared_photo_is_a_200_of_the_image_cached_privately()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var bytes = new byte[] { 9, 8, 7 };
        site.Bus.WhenInvokedMessageOf<GetSharedRecipePhotoImage>(q =>
                q.Caller.HouseholdId == Household
                && q.CookbookId == CookbookId
                && q.RecipeId == RecipeId
                && q.Variant == "640.avif"
            )
            .RespondWith(Result.Ok(new Blob(bytes, "image/avif")));

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Shared}/{CookbookId}/recipes/{RecipeId}/photo/640.avif?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert.That(response.Headers.CacheControl!.Private).IsTrue();
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(bytes, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("ListCookbookShares", "no-such-cookbook", 404, null)]
    [Arguments("CreateCookbookShare", "no-such-cookbook", 404, null)]
    [Arguments("EndCookbookShare", "no-such-cookbook-share", 404, null)]
    [Arguments(
        "AcceptCookbookShare",
        "cookbook-share-not-usable",
        404,
        "That link cannot be used. It may have expired, been used or been withdrawn."
    )]
    [Arguments(
        "AcceptCookbookShare",
        "cookbook-already-yours",
        409,
        "That cookbook is already your household's own."
    )]
    [Arguments("GetSharedCookbook", "no-such-cookbook", 404, null)]
    [Arguments("LeaveSharedCookbook", "no-such-cookbook", 404, null)]
    [Arguments("GetSharedRecipe", "no-such-cookbook", 404, null)]
    [Arguments("GetSharedRecipe", "no-such-recipe", 404, null)]
    [Arguments("SetCookbookShareRole", "no-such-cookbook-share", 404, null)]
    [Arguments(
        "UpdateSharedRecipe",
        "cookbook-read-only",
        403,
        "Your household can read this cookbook, not change it."
    )]
    [Arguments("UpdateSharedRecipe", "no-such-cookbook", 404, null)]
    [Arguments("UpdateSharedRecipe", "no-such-recipe", 404, null)]
    [Arguments("UpdateSharedRecipe", "recipe-changed", 409, null)]
    [Arguments("UpdateSharedRecipe", "recipe-invalid", 400, "The recipe's title is missing.")]
    [Arguments(
        "TakeRecipeOutOfSharedCookbook",
        "cookbook-read-only",
        403,
        "Your household can read this cookbook, not change it."
    )]
    [Arguments("TakeRecipeOutOfSharedCookbook", "no-such-cookbook", 404, null)]
    [Arguments(
        "SetSharedCookbookOrder",
        "cookbook-read-only",
        403,
        "Your household can read this cookbook, not change it."
    )]
    [Arguments("SetSharedCookbookOrder", "no-such-cookbook", 404, null)]
    [Arguments("SetSharedCookbookOrder", "cookbook-order-mismatch", 409, null)]
    [Arguments("SaveCopyOfSharedRecipe", "no-such-cookbook", 404, null)]
    [Arguments("SaveCopyOfSharedRecipe", "no-such-recipe", 404, null)]
    [Arguments("GetSharedRecipePhotoImage", "no-such-cookbook", 404, null)]
    [Arguments("GetSharedRecipePhotoImage", "no-such-recipe", 404, null)]
    [Arguments("GetSharedRecipePhotoImage", "no-such-recipe-photo", 404, null)]
    public async Task Each_refusal_is_its_problem_with_its_status(
        string endpoint,
        string slug,
        int status,
        string? detail
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        IError refusal = slug switch
        {
            "cookbook-read-only" => new CookbookReadOnly(),
            "cookbook-order-mismatch" => new CookbookOrderMismatch(),
            "recipe-changed" => new RecipeVersionConflict(),
            "recipe-invalid" => new RecipeInvalid("title", "is missing"),
            "no-such-cookbook" => new NoSuchCookbook(),
            "no-such-recipe" => new NoSuchRecipe(),
            "no-such-recipe-photo" => new KungFood.Application.RecipePhotos.NoSuchRecipePhoto(),
            "no-such-cookbook-share" => new NoSuchCookbookShare(),
            "cookbook-already-yours" => new CookbookAlreadyYours(),
            _ => new CookbookShareNotUsable(),
        };
        switch (endpoint)
        {
            case "ListCookbookShares":
                site.Bus.WhenInvokedMessageOf<ListCookbookShares>()
                    .RespondWith(Result.Fail<IReadOnlyList<CookbookShareListing>>(refusal));
                break;
            case "CreateCookbookShare":
                site.Bus.WhenInvokedMessageOf<CreateCookbookShare>()
                    .RespondWith(Result.Fail<IssuedCookbookShare>(refusal));
                break;
            case "EndCookbookShare":
                site.Bus.WhenInvokedMessageOf<EndCookbookShare>().RespondWith(Result.Fail(refusal));
                break;
            case "AcceptCookbookShare":
                site.Bus.WhenInvokedMessageOf<AcceptCookbookShare>()
                    .RespondWith(Result.Fail<SharedCookbookListing>(refusal));
                break;
            case "SetCookbookShareRole":
                site.Bus.WhenInvokedMessageOf<SetCookbookShareRole>()
                    .RespondWith(Result.Fail(refusal));
                break;
            case "UpdateSharedRecipe":
                site.Bus.WhenInvokedMessageOf<UpdateSharedRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "TakeRecipeOutOfSharedCookbook":
                site.Bus.WhenInvokedMessageOf<TakeRecipeOutOfSharedCookbook>()
                    .RespondWith(Result.Fail(refusal));
                break;
            case "SetSharedCookbookOrder":
                site.Bus.WhenInvokedMessageOf<SetSharedCookbookOrder>()
                    .RespondWith(Result.Fail(refusal));
                break;
            case "GetSharedCookbook":
                site.Bus.WhenInvokedMessageOf<GetSharedCookbook>()
                    .RespondWith(Result.Fail<SharedCookbookContents>(refusal));
                break;
            case "LeaveSharedCookbook":
                site.Bus.WhenInvokedMessageOf<LeaveSharedCookbook>()
                    .RespondWith(Result.Fail(refusal));
                break;
            case "GetSharedRecipe":
                site.Bus.WhenInvokedMessageOf<GetSharedRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "SaveCopyOfSharedRecipe":
                site.Bus.WhenInvokedMessageOf<SaveCopyOfSharedRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            default:
                site.Bus.WhenInvokedMessageOf<GetSharedRecipePhotoImage>()
                    .RespondWith(Result.Fail<Blob>(refusal));
                break;
        }

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        if (detail is not null)
            await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
        if (slug == "recipe-invalid")
            await Assert.That(problem.GetProperty("field").GetString()).IsEqualTo("title");
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_sharing_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_sharing_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "ListCookbookShares",
            "CreateCookbookShare",
            "EndCookbookShare",
            "SetCookbookShareRole",
            "AcceptCookbookShare",
            "UpdateSharedRecipe",
            "TakeRecipeOutOfSharedCookbook",
            "SetSharedCookbookOrder",
            "ListSharedCookbooks",
            "GetSharedCookbook",
            "LeaveSharedCookbook",
            "GetSharedRecipe",
            "SaveCopyOfSharedRecipe",
            "GetSharedRecipePhotoImage",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var read = $"{Shared}/{CookbookId}";
        var (method, path, body) = endpoint switch
        {
            "ListCookbookShares" => (HttpMethod.Get, Shares, null),
            "CreateCookbookShare" => (HttpMethod.Post, Shares, (object?)new { role = "Viewer" }),
            "SetCookbookShareRole" => (
                HttpMethod.Put,
                $"{Shares}/{ShareId}",
                (object?)new { role = "Viewer" }
            ),
            "UpdateSharedRecipe" => (
                HttpMethod.Put,
                $"{read}/recipes/{RecipeId}",
                (object?)new { version = 1, title = "x" }
            ),
            "TakeRecipeOutOfSharedCookbook" => (
                HttpMethod.Delete,
                $"{read}/recipes/{RecipeId}",
                null
            ),
            "SetSharedCookbookOrder" => (
                HttpMethod.Put,
                $"{read}/order",
                (object?)new { recipeIds = Array.Empty<Guid>() }
            ),
            "EndCookbookShare" => (HttpMethod.Delete, $"{Shares}/{ShareId}", null),
            "AcceptCookbookShare" => (
                HttpMethod.Post,
                $"{Shared}/accept",
                (object?)new { token = "x" }
            ),
            "ListSharedCookbooks" => (HttpMethod.Get, Shared, null),
            "GetSharedCookbook" => (HttpMethod.Get, read, null),
            "LeaveSharedCookbook" => (HttpMethod.Delete, read, null),
            "GetSharedRecipe" => (HttpMethod.Get, $"{read}/recipes/{RecipeId}", null),
            "SaveCopyOfSharedRecipe" => (HttpMethod.Post, $"{read}/recipes/{RecipeId}/copy", null),
            _ => (HttpMethod.Get, $"{read}/recipes/{RecipeId}/photo/640.avif", null),
        };
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }
}
