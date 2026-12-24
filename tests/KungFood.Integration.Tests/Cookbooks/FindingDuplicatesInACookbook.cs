using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class FindingDuplicatesInACookbook
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<IReadOnlyList<DuplicateGroup>>> Find(Caller who, Cookbook cookbook) =>
        App.Send<Result<IReadOnlyList<DuplicateGroup>>>(
            new FindCookbookDuplicates(who, cookbook.Id)
        );

    private async Task<Recipe> Make(
        Caller who,
        string title,
        string? source = null,
        params string[] foods
    ) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                .. foods.Select(food => new IngredientLineInput(
                                    food,
                                    null,
                                    null,
                                    null,
                                    food,
                                    null
                                )),
                            ]
                        ),
                    ],
                    [],
                    Provenance: source is null
                        ? null
                        : new RecipeProvenance(
                            new Uri(source),
                            ExtractionSource.JsonLd,
                            null,
                            Noon,
                            1
                        )
                )
            )
        ).Value;

    private async Task<Recipe> AddAndReturnAsync(Caller who, Cookbook cookbook, Recipe recipe)
    {
        await App.Add(who, cookbook, recipe);
        return recipe;
    }

    [Test]
    public async Task Recipes_saved_from_one_page_and_recipes_with_matching_names_and_similar_ones_are_found_in_groups_in_the_cookbooks_order()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        string[] foods = ["flour", "sugar", "egg", "butter", "milk"];
        var page = $"https://kitchen.example/{tag}";
        var first = await AddAndReturnAsync(sam, cookbook, await Make(sam, $"Pie {tag}", page));
        var banana = await AddAndReturnAsync(
            sam,
            cookbook,
            await Make(sam, $"Banana bread {tag}", null, foods)
        );
        var alone = await AddAndReturnAsync(
            sam,
            cookbook,
            await Make(sam, $"Salad {tag}", null, "kale")
        );
        var second = await AddAndReturnAsync(
            sam,
            cookbook,
            await Make(sam, $"Dinner {tag}", $"http://www.kitchen.example/{tag}/?ref=x")
        );
        var grandma = await AddAndReturnAsync(
            sam,
            cookbook,
            await Make(sam, $"Grandmas banana bread {tag}", null, foods)
        );

        var found = await Find(sam, cookbook);

        await Assert.That(found.IsSuccess).IsTrue();
        await Assert.That(found.Value).Count().IsEqualTo(2);
        await Assert
            .That(found.Value[0].RecipeIds)
            .IsEquivalentTo([first.Id, second.Id], CollectionOrdering.Matching);
        await Assert.That(found.Value[0].Reasons).IsEquivalentTo([LookalikeReason.SameSource]);
        await Assert
            .That(found.Value[1].RecipeIds)
            .IsEquivalentTo([banana.Id, grandma.Id], CollectionOrdering.Matching);
        await Assert.That(found.Value[1].Reasons).IsEquivalentTo([LookalikeReason.SimilarContent]);
        await Assert.That(found.Value.SelectMany(g => g.RecipeIds)).DoesNotContain(alone.Id);
    }

    [Test]
    public async Task A_lookalike_in_the_household_but_not_in_the_cookbook_is_not_listed()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        await AddAndReturnAsync(sam, cookbook, await Make(sam, $"Pie {tag}"));
        await AddAndReturnAsync(sam, cookbook, await Make(sam, $"Soup {tag}"));
        await Make(sam, $"Pie {tag}");

        var found = await Find(sam, cookbook);

        await Assert.That(found.Value).IsEmpty();
    }

    [Test]
    public async Task Removing_a_recipe_of_a_group_from_the_cookbook_ends_the_group_and_the_recipe_stays_in_the_household()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var one = await AddAndReturnAsync(sam, cookbook, await Make(sam, $"Pie {tag}"));
        var two = await AddAndReturnAsync(sam, cookbook, await Make(sam, $"Pie {tag}"));
        await Assert.That((await Find(sam, cookbook)).Value).Count().IsEqualTo(1);

        var removed = await App.Send<Result>(
            new RemoveRecipeFromCookbook(sam, cookbook.Id, two.Id)
        );

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That((await Find(sam, cookbook)).Value).IsEmpty();
        var kept = await App.Send<Result<Recipe>>(new GetRecipe(sam, two.Id));
        await Assert.That(kept.IsSuccess).IsTrue();
        await Assert
            .That((await App.OpenCookbookAsync(sam, cookbook)).Recipes.Select(r => r.Id))
            .IsEquivalentTo([one.Id]);
    }

    [Test]
    public async Task A_cookbook_of_another_household_or_one_only_shared_with_this_household_is_not_found()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.ShareCookbookAsync(
            sam,
            alex,
            $"Weeknights {tag}",
            $"Pie {tag}",
            $"Pie {tag}"
        );

        var byOwner = await Find(sam, cookbook);
        var byReader = await Find(alex, cookbook);

        await Assert.That(byOwner.Value).Count().IsEqualTo(1);
        await Assert.That(byReader.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That(
                (await Find(await App.CreateHouseholdAsync(), cookbook)).HasError<NoSuchCookbook>()
            )
            .IsTrue();
    }

    [Test]
    public async Task A_cookbook_with_fewer_than_two_recipes_has_nothing_to_find()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var empty = await Find(sam, cookbook);
        await AddAndReturnAsync(sam, cookbook, await Make(sam, "Pie"));
        var one = await Find(sam, cookbook);

        await Assert.That(empty.Value).IsEmpty();
        await Assert.That(one.Value).IsEmpty();
    }

    private Task<Result> SetDifferent(
        Caller who,
        Cookbook cookbook,
        bool different,
        params Recipe[] recipes
    ) =>
        App.Send<Result>(
            new SetRecipesDifferent(who, cookbook.Id, [.. recipes.Select(r => r.Id)], different)
        );

    [Test]
    public async Task Recipes_marked_as_different_are_not_grouped_again_in_any_cookbook_until_it_is_undone()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = ImportScenes.CreateUniqueWord();
        var (weeknights, sundays) = (
            await App.MakeCookbook(sam, "Weeknights"),
            await App.MakeCookbook(sam, "Sundays")
        );
        var recipes = new List<Recipe>();
        for (var i = 0; i < 3; i++)
            recipes.Add(await AddAndReturnAsync(sam, weeknights, await Make(sam, title)));
        foreach (var recipe in recipes)
            await App.Add(sam, sundays, recipe);

        var marked = await SetDifferent(sam, weeknights, true, [.. recipes]);
        var again = await SetDifferent(sam, weeknights, true, [.. recipes]);
        var here = (await Find(sam, weeknights)).Value;
        var elsewhere = (await Find(sam, sundays)).Value;
        var fourth = await AddAndReturnAsync(sam, weeknights, await Make(sam, title));
        var throughTheFourth = (await Find(sam, weeknights)).Value;
        await App.Send<Result>(new RemoveRecipeFromCookbook(sam, weeknights.Id, fourth.Id));
        var undone = await SetDifferent(sam, sundays, false, [.. recipes]);
        var back = (await Find(sam, weeknights)).Value;

        await Assert.That(marked.IsSuccess && again.IsSuccess && undone.IsSuccess).IsTrue();
        await Assert.That(here).IsEmpty();
        await Assert.That(elsewhere).IsEmpty();
        await Assert.That(throughTheFourth.Single().RecipeIds.Count).IsEqualTo(4);
        await Assert.That(back.Single().RecipeIds.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Marking_recipes_outside_the_cookbook_or_fewer_than_two_or_another_households_cookbook_is_refused_and_keeps_nothing()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var title = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await AddAndReturnAsync(sam, cookbook, await Make(sam, title));
        var b = await AddAndReturnAsync(sam, cookbook, await Make(sam, title));
        var outside = await Make(sam, title);

        var withOutside = await SetDifferent(sam, cookbook, true, a, b, outside);
        var alone = await SetDifferent(sam, cookbook, true, a);
        var theirs = await SetDifferent(alex, cookbook, true, a, b);

        await Assert.That(withOutside.HasError<CookbookDuplicatesMismatch>()).IsTrue();
        await Assert.That(alone.HasError<CookbookDuplicatesMismatch>()).IsTrue();
        await Assert.That(theirs.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That((await Find(sam, cookbook)).Value.Count).IsEqualTo(1);
    }
}
