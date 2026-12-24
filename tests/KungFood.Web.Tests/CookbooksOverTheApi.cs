using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The cookbook endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a cookbook
/// does is tested on Postgres, in KungFood.Integration.Tests/Cookbooks.
/// </summary>
public class CookbooksOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid CookbookId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid SoupsId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}";

    private static readonly Cookbook Weeknights = new(
        CookbookId,
        "Weeknights",
        null,
        Day,
        Day,
        [RecipeId]
    );

    [Test]
    public async Task The_list_is_a_200_of_each_cookbook_with_its_recipe_count_and_its_description_only_when_it_has_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var holidays = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListCookbooks>(q => q.Caller.HouseholdId == Household)
            .RespondWith<IReadOnlyList<CookbookListing>>([
                new CookbookListing(holidays, "Holidays", "Big meals", 1)
                {
                    Colour = CookbookColour.Rust,
                    Cover = new CookbookCover(RecipeId, "Chili", null, true),
                    SharedWith = ["Lee's"],
                },
                new CookbookListing(CookbookId, "Weeknights", null, 0),
            ]);

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/cookbooks");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$$"""[{"id":"{{{holidays}}}","name":"Holidays","recipeCount":1,"colour":"Rust","sharedWith":["Lee's"],"description":"Big meals","cover":{"recipeId":"{{{RecipeId}}}","title":"Chili","chosen":true}},{"id":"{{{CookbookId}}}","name":"Weeknights","recipeCount":0,"colour":"Green","sharedWith":[]}]"""
            );
    }

    [Test]
    public async Task Reading_a_cookbook_is_a_200_of_its_recipes_in_the_order_given_shaped_as_the_recipe_list()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var beans = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetCookbook>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok(
                    new CookbookContents(
                        Weeknights with
                        {
                            Description = "Fast",
                            UnsectionedRecipeIds = [RecipeId],
                            Sections =
                            [
                                new CookbookSection(SoupsId, "Soups", [beans]),
                                new(Guid.NewGuid(), "Bakes", []),
                            ],
                        },
                        [
                            new RecipeListing(RecipeId, "Chili", Day, Tags: ["spicy"]),
                            new RecipeListing(beans, "Beans", Day),
                        ]
                    )
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/cookbooks/{CookbookId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(read.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "recipes", "sections", "description"]);
        await Assert.That(read.GetProperty("id").GetGuid()).IsEqualTo(CookbookId);
        await Assert.That(read.GetProperty("name").GetString()).IsEqualTo("Weeknights");
        await Assert.That(read.GetProperty("description").GetString()).IsEqualTo("Fast");
        var recipes = read.GetProperty("recipes");
        await Assert
            .That(recipes.EnumerateArray().Select(r => r.GetProperty("id").GetGuid()))
            .IsEquivalentTo([RecipeId, beans], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(recipes[0].GetProperty("title").GetString()).IsEqualTo("Chili");
        var sections = read.GetProperty("sections");
        await Assert
            .That(sections.EnumerateArray().Select(x => x.GetProperty("name").GetString()!))
            .IsEquivalentTo(["Soups", "Bakes"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(sections[0].GetProperty("id").GetGuid()).IsEqualTo(SoupsId);
        await Assert
            .That(sections[0].GetProperty("recipeIds").EnumerateArray().Select(x => x.GetGuid()))
            .IsEquivalentTo([beans]);
        await Assert.That(sections[1].GetProperty("recipeIds").GetArrayLength()).IsEqualTo(0);
        await Assert.That(recipes[0].GetProperty("tags")[0].GetString()).IsEqualTo("spicy");
    }

    [Test]
    public async Task Creating_a_cookbook_is_a_201_with_its_location_and_no_description_member_when_there_is_none()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateCookbook>(c =>
                c.Caller.HouseholdId == Household
                && c.Name == "  Week   nights "
                && c.Description == "Fast"
            )
            .RespondWith(Result.Ok(Weeknights with { UnsectionedRecipeIds = [] }));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/cookbooks",
                new { name = "  Week   nights ", description = "Fast" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(response.Headers.Location!.AbsolutePath)
            .IsEqualTo($"{Root}/cookbooks/{CookbookId}");
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{CookbookId}}","name":"Weeknights","recipeCount":0,"colour":"Green","sharedWith":[]}"""
            );
    }

    [Test]
    public async Task A_body_without_a_name_is_sent_on_as_an_empty_name_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateCookbook>(c => c.Name == "" && c.Description is null)
            .RespondWith(Result.Fail<Cookbook>(new CookbookNameInvalid(CookbookNameProblem.Blank)));

        var response = await site.CreateClient(Sam).PostAsJsonAsync($"{Root}/cookbooks", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Changing_a_cookbook_is_a_200_of_the_cookbook_as_changed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateCookbook>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.Name == "Midweek"
                && c.Description == "Mine"
                && c.Colour == CookbookColour.Plum
            )
            .RespondWith(
                Result.Ok(
                    new CookbookListing(CookbookId, "Midweek", "Mine", 1)
                    {
                        Colour = CookbookColour.Plum,
                    }
                )
            );

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}",
                new
                {
                    name = "Midweek",
                    description = "Mine",
                    colour = "Plum",
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{CookbookId}}","name":"Midweek","recipeCount":1,"colour":"Plum","sharedWith":[],"description":"Mine"}"""
            );
    }

    [Test]
    [Arguments("DeleteCookbook")]
    [Arguments("AddRecipeToCookbook")]
    [Arguments("RemoveRecipeFromCookbook")]
    [Arguments("RemoveCookbookSection")]
    public async Task A_change_that_has_nothing_to_show_is_a_204_with_no_body(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, null);

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
    }

    [Test]
    public async Task Setting_the_order_is_a_204_and_sends_the_ids_on_in_the_order_given()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<SetCookbookOrder>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeIds.SequenceEqual([second, first])
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/order",
                new { recipeIds = new[] { second, first } }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Choosing_the_cover_is_a_204_and_sends_the_recipe_on_or_none(bool chosen)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Guid? recipe = chosen ? RecipeId : null;
        site.Bus.WhenInvokedMessageOf<SetCookbookCover>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeId == recipe
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/cookbooks/{CookbookId}/cover", new { recipeId = recipe });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Marking_recipes_as_different_is_a_204_and_sends_the_recipes_and_which_way_on(
        bool different
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var other = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetRecipesDifferent>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.RecipeIds.SequenceEqual([RecipeId, other])
                && c.Different == different
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/duplicates/different",
                new { recipeIds = new[] { RecipeId, other }, different }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_order_without_ids_is_sent_on_as_an_empty_order_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetCookbookOrder>(c => c.RecipeIds.Count == 0)
            .RespondWith(Result.Fail(new CookbookOrderMismatch()));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/cookbooks/{CookbookId}/order", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Making_a_section_is_a_201_of_the_section_with_the_cookbook_as_its_location()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddCookbookSection>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.Name == "  Soups "
            )
            .RespondWith(Result.Ok(new CookbookSection(SoupsId, "Soups", [])));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/cookbooks/{CookbookId}/sections", new { name = "  Soups " });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(response.Headers.Location!.AbsolutePath)
            .IsEqualTo($"{Root}/cookbooks/{CookbookId}");
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo($$"""{"id":"{{SoupsId}}","name":"Soups","recipeIds":[]}""");
    }

    [Test]
    public async Task Renaming_a_section_is_a_200_of_the_section_as_changed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (beans, other) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<RenameCookbookSection>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.SectionId == SoupsId
                && c.Name == "Stews"
            )
            .RespondWith(Result.Ok(new CookbookSection(SoupsId, "Stews", [beans, other])));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/sections/{SoupsId}",
                new { name = "Stews" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{SoupsId}}","name":"Stews","recipeIds":["{{beans}}","{{other}}"]}"""
            );
    }

    [Test]
    public async Task A_body_without_a_name_for_a_section_is_sent_on_as_an_empty_name_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddCookbookSection>(c => c.Name == "")
            .RespondWith(
                Result.Fail<CookbookSection>(
                    new CookbookSectionNameInvalid(CookbookNameProblem.Blank)
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/cookbooks/{CookbookId}/sections", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Setting_the_order_with_sections_sends_the_recipes_in_no_section_and_each_section_on_in_the_order_given()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        var bakes = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SetCookbookOrder>(c =>
                c.CookbookId == CookbookId
                && c.RecipeIds.SequenceEqual([first])
                && c.Sections.Select(x => x.Id).SequenceEqual([bakes, SoupsId])
                && c.Sections[0].RecipeIds.Count == 0
                && c.Sections[1].RecipeIds.SequenceEqual([second])
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/order",
                new
                {
                    recipeIds = new[] { first },
                    sections = new object[]
                    {
                        new { id = bakes, recipeIds = Array.Empty<Guid>() },
                        new { id = SoupsId, recipeIds = new[] { second } },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_order_without_sections_is_sent_on_with_none_for_the_rules_to_refuse_when_the_cookbook_has_some()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetCookbookOrder>(c => c.Sections.Count == 0)
            .RespondWith(Result.Fail(new CookbookOrderMismatch()));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/order",
                new { recipeIds = new[] { RecipeId } }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Suggesting_sections_is_a_200_of_each_section_with_its_id_or_null_for_a_new_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<SuggestCookbookSections>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<SuggestedSection>>([
                    new SuggestedSection(SoupsId, "Soups", [first]),
                    new SuggestedSection(null, "Salads", [second, first]),
                ])
            );

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Root}/cookbooks/{CookbookId}/section-suggestions", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"sections":[{"sectionId":"{{SoupsId}}","name":"Soups","recipeIds":["{{first}}"]},{"sectionId":null,"name":"Salads","recipeIds":["{{second}}","{{first}}"]}]}"""
            );
    }

    [Test]
    public async Task Finding_duplicates_is_a_200_of_each_group_with_its_recipes_and_reasons_by_name()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second, third) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<FindCookbookDuplicates>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<DuplicateGroup>>([
                    new DuplicateGroup(
                        [first, second, third],
                        [LookalikeReason.SameSource, LookalikeReason.SimilarContent]
                    ),
                ])
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/cookbooks/{CookbookId}/duplicates");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"groups":[{"recipeIds":["{{first}}","{{second}}","{{third}}"],"reasons":["SameSource","SimilarContent"]}]}"""
            );
    }

    [Test]
    public async Task Accepting_sections_sends_each_on_in_the_order_given_and_answers_the_cookbooks_sections()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookSections>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.Sections.Count == 2
                && c.Sections[0].SectionId == SoupsId
                && c.Sections[0].RecipeIds.SequenceEqual([first])
                && c.Sections[1].SectionId == null
                && c.Sections[1].Name == "Salads"
                && c.Sections[1].RecipeIds.SequenceEqual([second])
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<CookbookSection>>([
                    new CookbookSection(SoupsId, "Soups", [first]),
                    new CookbookSection(Guid.Empty, "Salads", [second]),
                ])
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/sections/accepted",
                new
                {
                    sections = new object[]
                    {
                        new
                        {
                            sectionId = SoupsId,
                            name = "ignored",
                            recipeIds = new[] { first },
                        },
                        new { name = "Salads", recipeIds = new[] { second } },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(read.EnumerateArray().Select(x => x.GetProperty("name").GetString()!))
            .IsEquivalentTo(
                ["Soups", "Salads"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(read[0].GetProperty("id").GetGuid()).IsEqualTo(SoupsId);
        await Assert.That(read[1].GetProperty("recipeIds")[0].GetGuid()).IsEqualTo(second);
    }

    [Test]
    public async Task A_body_without_sections_is_sent_on_as_none_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookSections>(c => c.Sections.Count == 0)
            .RespondWith(
                Result.Fail<IReadOnlyList<CookbookSection>>(new SuggestedSectionsMismatch())
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/cookbooks/{CookbookId}/sections/accepted", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Suggesting_tags_is_a_200_of_each_tag_with_whether_it_is_new_and_its_recipes_by_id_and_title()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<SuggestCookbookTags>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<SuggestedTag>>([
                    new SuggestedTag("Soup", false, [new(first, "Lentil soup")]),
                    new SuggestedTag(
                        "Salad",
                        true,
                        [new(second, "Slaw"), new(first, "Lentil soup")]
                    ),
                ])
            );

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Root}/cookbooks/{CookbookId}/tag-suggestions", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"tags":[{"label":"Soup","isNew":false,"recipes":[{"id":"{{first}}","title":"Lentil soup"}]},{"label":"Salad","isNew":true,"recipes":[{"id":"{{second}}","title":"Slaw"},{"id":"{{first}}","title":"Lentil soup"}]}]}"""
            );
    }

    [Test]
    public async Task Accepting_tags_sends_each_on_in_the_order_given_and_answers_how_many_recipes_changed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookTags>(c =>
                c.Caller.HouseholdId == Household
                && c.CookbookId == CookbookId
                && c.Tags.Count == 2
                && c.Tags[0].Label == "Soup"
                && c.Tags[0].RecipeIds.SequenceEqual([first, second])
                && c.Tags[1].Label == "Quick"
                && c.Tags[1].RecipeIds.SequenceEqual([second])
            )
            .RespondWith(Result.Ok(2));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/cookbooks/{CookbookId}/tags/accepted",
                new
                {
                    tags = new object[]
                    {
                        new { label = "Soup", recipeIds = new[] { first, second } },
                        new { label = "Quick", recipeIds = new[] { second } },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"recipes":2}""");
    }

    [Test]
    public async Task A_body_without_tags_is_sent_on_as_none_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookTags>(c => c.Tags.Count == 0)
            .RespondWith(Result.Fail<int>(new SuggestedTagsMismatch()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/cookbooks/{CookbookId}/tags/accepted", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_cookbooks_of_a_recipe_are_a_200_of_ids_and_names_in_the_order_given()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var holidays = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListCookbooksOfRecipe>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<CookbookRef>>([
                    new CookbookRef(holidays, "Holidays"),
                    new CookbookRef(CookbookId, "Weeknights"),
                ])
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/recipes/{RecipeId}/cookbooks");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""[{"id":"{{holidays}}","name":"Holidays"},{"id":"{{CookbookId}}","name":"Weeknights"}]"""
            );
    }

    [Test]
    [Arguments("GetCookbook", "no-such-cookbook", 404, null)]
    [Arguments("CreateCookbook", "cookbook-name-invalid", 400, "blank")]
    [Arguments("CreateCookbook", "cookbook-name-invalid", 400, "too-long")]
    [Arguments("CreateCookbook", "cookbook-description-too-long", 400, null)]
    [Arguments("CreateCookbook", "cookbook-name-taken", 409, null)]
    [Arguments("UpdateCookbook", "no-such-cookbook", 404, null)]
    [Arguments("UpdateCookbook", "cookbook-name-invalid", 400, "blank")]
    [Arguments("UpdateCookbook", "cookbook-name-invalid", 400, "too-long")]
    [Arguments("UpdateCookbook", "cookbook-description-too-long", 400, null)]
    [Arguments("UpdateCookbook", "cookbook-name-taken", 409, null)]
    [Arguments("DeleteCookbook", "no-such-cookbook", 404, null)]
    [Arguments("AddRecipeToCookbook", "no-such-cookbook", 404, null)]
    [Arguments("AddRecipeToCookbook", "no-such-recipe", 404, null)]
    [Arguments("AddRecipeToCookbook", "cookbook-full", 409, null)]
    [Arguments("RemoveRecipeFromCookbook", "no-such-cookbook", 404, null)]
    [Arguments("SetCookbookOrder", "no-such-cookbook", 404, null)]
    [Arguments("SetCookbookOrder", "cookbook-order-mismatch", 409, null)]
    [Arguments("ListCookbooksOfRecipe", "no-such-recipe", 404, null)]
    [Arguments("AddCookbookSection", "no-such-cookbook", 404, null)]
    [Arguments("AddCookbookSection", "cookbook-section-name-invalid", 400, "blank")]
    [Arguments("AddCookbookSection", "cookbook-section-name-invalid", 400, "too-long")]
    [Arguments("AddCookbookSection", "cookbook-section-name-taken", 409, null)]
    [Arguments("AddCookbookSection", "cookbook-sections-full", 409, null)]
    [Arguments("RenameCookbookSection", "no-such-cookbook", 404, null)]
    [Arguments("RenameCookbookSection", "no-such-cookbook-section", 404, null)]
    [Arguments("RenameCookbookSection", "cookbook-section-name-invalid", 400, "blank")]
    [Arguments("RenameCookbookSection", "cookbook-section-name-taken", 409, null)]
    [Arguments("SuggestCookbookSections", "no-such-cookbook", 404, null)]
    [Arguments("SuggestCookbookSections", "model-budget-spent", 429, null)]
    [Arguments("SuggestCookbookSections", "model-answer-not-usable", 502, null)]
    [Arguments("SuggestCookbookSections", "model-unavailable", 503, null)]
    [Arguments("AddSuggestedCookbookSections", "no-such-cookbook", 404, null)]
    [Arguments("AddSuggestedCookbookSections", "cookbook-sections-mismatch", 409, null)]
    [Arguments("AddSuggestedCookbookSections", "cookbook-section-name-invalid", 400, "blank")]
    [Arguments("AddSuggestedCookbookSections", "cookbook-section-name-invalid", 400, "too-long")]
    [Arguments("AddSuggestedCookbookSections", "cookbook-section-name-taken", 409, null)]
    [Arguments("AddSuggestedCookbookSections", "cookbook-sections-full", 409, null)]
    [Arguments("SuggestCookbookTags", "no-such-cookbook", 404, null)]
    [Arguments("SuggestCookbookTags", "model-budget-spent", 429, null)]
    [Arguments("SuggestCookbookTags", "model-answer-not-usable", 502, null)]
    [Arguments("SuggestCookbookTags", "model-unavailable", 503, null)]
    [Arguments("AddSuggestedCookbookTags", "no-such-cookbook", 404, null)]
    [Arguments("AddSuggestedCookbookTags", "cookbook-tags-mismatch", 409, null)]
    [Arguments("AddSuggestedCookbookTags", "tag-name-invalid", 400, "blank")]
    [Arguments("AddSuggestedCookbookTags", "recipe-changed", 409, null)]
    [Arguments("FindCookbookDuplicates", "no-such-cookbook", 404, null)]
    [Arguments("RemoveCookbookSection", "no-such-cookbook", 404, null)]
    [Arguments("RemoveCookbookSection", "no-such-cookbook-section", 404, null)]
    [Arguments("SetCookbookCover", "no-such-cookbook", 404, null)]
    [Arguments("SetCookbookCover", "no-such-recipe", 404, null)]
    [Arguments("SetRecipesDifferent", "no-such-cookbook", 404, null)]
    [Arguments("SetRecipesDifferent", "cookbook-duplicates-mismatch", 409, null)]
    public async Task Each_refusal_is_its_problem_with_its_status(
        string endpoint,
        string slug,
        int status,
        string? reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, CreateRefusal(slug, reason));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        await Assert
            .That(problem.TryGetProperty("reason", out var given) ? given.GetString() : null)
            .IsEqualTo(reason);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_cookbook_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_cookbook_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_cookbooks(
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
            "ListCookbooks",
            "GetCookbook",
            "CreateCookbook",
            "UpdateCookbook",
            "DeleteCookbook",
            "AddRecipeToCookbook",
            "RemoveRecipeFromCookbook",
            "SetCookbookOrder",
            "ListCookbooksOfRecipe",
            "AddCookbookSection",
            "RenameCookbookSection",
            "RemoveCookbookSection",
            "SuggestCookbookSections",
            "AddSuggestedCookbookSections",
            "SuggestCookbookTags",
            "AddSuggestedCookbookTags",
            "FindCookbookDuplicates",
            "SetCookbookCover",
            "SetRecipesDifferent",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var book = $"{Root}/cookbooks/{CookbookId}";
        var (method, path, body) = endpoint switch
        {
            "ListCookbooks" => (HttpMethod.Get, $"{Root}/cookbooks", null),
            "GetCookbook" => (HttpMethod.Get, book, null),
            "CreateCookbook" => (HttpMethod.Post, $"{Root}/cookbooks", new { name = "x" }),
            "UpdateCookbook" => (HttpMethod.Put, book, new { name = "x" }),
            "DeleteCookbook" => (HttpMethod.Delete, book, null),
            "AddRecipeToCookbook" => (HttpMethod.Put, $"{book}/recipes/{RecipeId}", null),
            "RemoveRecipeFromCookbook" => (HttpMethod.Delete, $"{book}/recipes/{RecipeId}", null),
            "SetCookbookOrder" => (
                HttpMethod.Put,
                $"{book}/order",
                (object?)new { recipeIds = new[] { RecipeId } }
            ),
            "AddCookbookSection" => (HttpMethod.Post, $"{book}/sections", new { name = "x" }),
            "RenameCookbookSection" => (
                HttpMethod.Put,
                $"{book}/sections/{SoupsId}",
                (object?)new { name = "x" }
            ),
            "RemoveCookbookSection" => (HttpMethod.Delete, $"{book}/sections/{SoupsId}", null),
            "SuggestCookbookSections" => (HttpMethod.Post, $"{book}/section-suggestions", null),
            "FindCookbookDuplicates" => (HttpMethod.Get, $"{book}/duplicates", null),
            "SuggestCookbookTags" => (HttpMethod.Post, $"{book}/tag-suggestions", null),
            "AddSuggestedCookbookTags" => (
                HttpMethod.Post,
                $"{book}/tags/accepted",
                new { tags = new[] { new { label = "Soup", recipeIds = new[] { RecipeId } } } }
            ),
            "AddSuggestedCookbookSections" => (
                HttpMethod.Post,
                $"{book}/sections/accepted",
                new
                {
                    sections = new[]
                    {
                        new
                        {
                            sectionId = (Guid?)null,
                            name = "x",
                            recipeIds = new[] { RecipeId },
                        },
                    },
                }
            ),
            "ListCookbooksOfRecipe" => (
                HttpMethod.Get,
                $"{Root}/recipes/{RecipeId}/cookbooks",
                null
            ),
            "SetCookbookCover" => (
                HttpMethod.Put,
                $"{book}/cover",
                (object?)new { recipeId = RecipeId }
            ),
            "SetRecipesDifferent" => (
                HttpMethod.Put,
                $"{book}/duplicates/different",
                (object?)new { recipeIds = new[] { RecipeId }, different = true }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    /// <summary>The answer the endpoint's message gets: the refusal, or success when there is none.</summary>
    private static void Answer(EdgeOnlySite site, string endpoint, IError? refusal)
    {
        var plain = refusal is null ? Result.Ok() : Result.Fail(refusal);
        var book = refusal is null ? Result.Ok(Weeknights) : Result.Fail<Cookbook>(refusal);
        switch (endpoint)
        {
            case "GetCookbook":
                site.Bus.WhenInvokedMessageOf<GetCookbook>()
                    .RespondWith(Result.Fail<CookbookContents>(refusal!));
                break;
            case "CreateCookbook":
                site.Bus.WhenInvokedMessageOf<CreateCookbook>().RespondWith(book);
                break;
            case "UpdateCookbook":
                site.Bus.WhenInvokedMessageOf<UpdateCookbook>()
                    .RespondWith(Result.Fail<CookbookListing>(refusal!));
                break;
            case "DeleteCookbook":
                site.Bus.WhenInvokedMessageOf<DeleteCookbook>(c => c.CookbookId == CookbookId)
                    .RespondWith(plain);
                break;
            case "AddRecipeToCookbook":
                site.Bus.WhenInvokedMessageOf<AddRecipeToCookbook>(c =>
                        c.CookbookId == CookbookId && c.RecipeId == RecipeId
                    )
                    .RespondWith(plain);
                break;
            case "RemoveRecipeFromCookbook":
                site.Bus.WhenInvokedMessageOf<RemoveRecipeFromCookbook>(c =>
                        c.CookbookId == CookbookId && c.RecipeId == RecipeId
                    )
                    .RespondWith(plain);
                break;
            case "SetCookbookOrder":
                site.Bus.WhenInvokedMessageOf<SetCookbookOrder>().RespondWith(plain);
                break;
            case "AddCookbookSection":
                site.Bus.WhenInvokedMessageOf<AddCookbookSection>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok(new CookbookSection(SoupsId, "x", []))
                            : Result.Fail<CookbookSection>(refusal)
                    );
                break;
            case "RenameCookbookSection":
                site.Bus.WhenInvokedMessageOf<RenameCookbookSection>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok(new CookbookSection(SoupsId, "x", []))
                            : Result.Fail<CookbookSection>(refusal)
                    );
                break;
            case "RemoveCookbookSection":
                site.Bus.WhenInvokedMessageOf<RemoveCookbookSection>(c => c.SectionId == SoupsId)
                    .RespondWith(plain);
                break;
            case "SuggestCookbookSections":
                site.Bus.WhenInvokedMessageOf<SuggestCookbookSections>()
                    .RespondWith(Result.Fail<IReadOnlyList<SuggestedSection>>(refusal!));
                break;
            case "SuggestCookbookTags":
                site.Bus.WhenInvokedMessageOf<SuggestCookbookTags>()
                    .RespondWith(Result.Fail<IReadOnlyList<SuggestedTag>>(refusal!));
                break;
            case "AddSuggestedCookbookTags":
                site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookTags>()
                    .RespondWith(Result.Fail<int>(refusal!));
                break;
            case "FindCookbookDuplicates":
                site.Bus.WhenInvokedMessageOf<FindCookbookDuplicates>()
                    .RespondWith(Result.Fail<IReadOnlyList<DuplicateGroup>>(refusal!));
                break;
            case "AddSuggestedCookbookSections":
                site.Bus.WhenInvokedMessageOf<AddSuggestedCookbookSections>()
                    .RespondWith(Result.Fail<IReadOnlyList<CookbookSection>>(refusal!));
                break;
            case "ListCookbooksOfRecipe":
                site.Bus.WhenInvokedMessageOf<ListCookbooksOfRecipe>()
                    .RespondWith(Result.Fail<IReadOnlyList<CookbookRef>>(refusal!));
                break;
            case "SetCookbookCover":
                site.Bus.WhenInvokedMessageOf<SetCookbookCover>().RespondWith(plain);
                break;
            case "SetRecipesDifferent":
                site.Bus.WhenInvokedMessageOf<SetRecipesDifferent>().RespondWith(plain);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? reason) =>
        slug switch
        {
            "no-such-cookbook" => new NoSuchCookbook(),
            "no-such-recipe" => new NoSuchRecipe(),
            "cookbook-name-invalid" => new CookbookNameInvalid(
                reason == "blank" ? CookbookNameProblem.Blank : CookbookNameProblem.TooLong
            ),
            "cookbook-description-too-long" => new CookbookDescriptionTooLong(
                CookbookRules.DescriptionMaxLength
            ),
            "cookbook-name-taken" => new CookbookNameTaken(),
            "cookbook-order-mismatch" => new CookbookOrderMismatch(),
            "cookbook-full" => new CookbookFull(CookbookRules.MaxRecipes),
            "no-such-cookbook-section" => new NoSuchCookbookSection(),
            "cookbook-section-name-invalid" => new CookbookSectionNameInvalid(
                reason == "blank" ? CookbookNameProblem.Blank : CookbookNameProblem.TooLong
            ),
            "cookbook-section-name-taken" => new CookbookSectionNameTaken(),
            "cookbook-sections-full" => new CookbookSectionsFull(CookbookRules.MaxSections),
            "cookbook-sections-mismatch" => new SuggestedSectionsMismatch(),
            "cookbook-tags-mismatch" => new SuggestedTagsMismatch(),
            "cookbook-duplicates-mismatch" => new CookbookDuplicatesMismatch(),
            "tag-name-invalid" => new TagNameInvalid(TagProblem.Blank),
            "recipe-changed" => new RecipeVersionConflict(),
            "model-budget-spent" => new ModelBudgetSpent(1.5m, 1m),
            "model-answer-not-usable" => new ModelAnswerNotUsable("not json"),
            "model-unavailable" => new ModelUnavailable("no model"),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
