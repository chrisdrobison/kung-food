using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class CollectingRecipesInCookbooks
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_cookbook_is_listed_with_no_recipes_under_its_cleaned_name_and_description()
    {
        var sam = await App.CreateHouseholdAsync();
        var before = await App.ListCookbooksAsync(sam);

        var made = await App.MakeCookbook(sam, "  Week   nights ", " Done in thirty minutes ");

        await Assert.That(before).IsEmpty();
        var listed = await App.ListCookbooksAsync(sam);
        await Assert.That(listed.Count).IsEqualTo(1);
        await Assert.That(listed[0].Id).IsEqualTo(made.Id);
        await Assert.That(listed[0].Name).IsEqualTo("Week nights");
        await Assert.That(listed[0].Description).IsEqualTo("Done in thirty minutes");
        await Assert.That(listed[0].RecipeCount).IsEqualTo(0);
        await Assert.That((await App.OpenCookbookAsync(sam, made)).Recipes).IsEmpty();
    }

    [Test]
    public async Task Cookbooks_are_listed_by_name_without_regard_to_case_each_with_its_recipe_count()
    {
        var sam = await App.CreateHouseholdAsync();
        var (stew, soup) = (await App.MakeRecipe(sam, "Stew"), await App.MakeRecipe(sam, "Soup"));
        await App.MakeCookbook(sam, "banana", "Fruit");
        var apple = await App.MakeCookbook(sam, "Apple");
        await App.MakeCookbook(sam, "Cherry");
        var apricot = await App.MakeCookbook(sam, "apricot");
        await App.Add(sam, apple, stew);
        await App.Add(sam, apple, soup);
        await App.Add(sam, apricot, soup);

        var listed = await App.ListCookbooksAsync(sam);

        await Assert
            .That(listed.Select(c => $"{c.Name}:{c.RecipeCount}"))
            .IsEquivalentTo(
                ["Apple:2", "apricot:1", "banana:0", "Cherry:0"],
                CollectionOrdering.Matching
            );
        await Assert.That(listed[2].Description).IsEqualTo("Fruit");
        await Assert.That(listed[3].Description).IsNull();
    }

    [Test]
    public async Task A_recipe_added_to_a_cookbook_is_listed_by_it_and_the_recipe_knows_the_cookbook()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var chili = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Chili",
                    [],
                    [],
                    Facts: new RecipeFactsInput(PrepMinutes: 10, CookMinutes: 30, Tags: ["spicy"])
                )
            )
        ).Value;

        var added = await App.Add(sam, cookbook, chili);

        await Assert.That(added.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.Recipes.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
        await Assert.That(opened.Recipes[0].Tags).IsEquivalentTo(["spicy"]);
        await Assert.That(opened.Recipes[0].ShownMinutes).IsEqualTo(40);
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, chili.Id)
        );
        await Assert.That(of.Value).IsEquivalentTo([new CookbookRef(cookbook.Id, "Weeknights")]);
        await Assert.That((await App.ListCookbooksAsync(sam))[0].RecipeCount).IsEqualTo(1);
    }

    [Test]
    public async Task Recipes_are_added_at_the_end_and_adding_one_already_there_changes_nothing_not_even_the_updated_time()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "Ants on a log");
        var b = await App.MakeRecipe(sam, "Beans");
        var c = await App.MakeRecipe(sam, "Chili");

        App.Clock.Set(Noon.AddMinutes(1));
        await App.Add(sam, cookbook, b);
        await App.Add(sam, cookbook, c);
        App.Clock.Set(Noon.AddMinutes(2));
        await App.Add(sam, cookbook, a);
        App.Clock.Set(Noon.AddMinutes(3));
        var again = await App.Add(sam, cookbook, b);

        await Assert.That(again.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.JoinTitles()).IsEqualTo("Beans, Chili, Ants on a log");
        await Assert.That(opened.Cookbook.CreatedAt).IsEqualTo(Noon);
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon.AddMinutes(2));
    }

    [Test]
    public async Task The_cookbooks_holding_a_recipe_are_listed_by_name_without_regard_to_case()
    {
        var sam = await App.CreateHouseholdAsync();
        var (pie, rice) = (await App.MakeRecipe(sam, "Pie"), await App.MakeRecipe(sam, "Rice"));
        var zeta = await App.MakeCookbook(sam, "zeta");
        var alpha = await App.MakeCookbook(sam, "Alpha");
        var mid = await App.MakeCookbook(sam, "Mid");
        await App.Add(sam, zeta, pie);
        await App.Add(sam, alpha, pie);
        await App.Add(sam, alpha, rice);
        await App.Add(sam, mid, rice);

        var ofPie = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, pie.Id)
        );
        var ofRice = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, rice.Id)
        );

        await Assert
            .That(ofPie.Value)
            .IsEquivalentTo(
                [new CookbookRef(alpha.Id, "Alpha"), new CookbookRef(zeta.Id, "zeta")],
                CollectionOrdering.Matching
            );
        await Assert
            .That(ofRice.Value.Select(c => c.Name))
            .IsEquivalentTo(["Alpha", "Mid"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Removing_a_recipe_closes_the_gap_keeps_the_recipe_and_the_next_one_added_goes_after_the_rest()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "A");
        var b = await App.MakeRecipe(sam, "B");
        var c = await App.MakeRecipe(sam, "C");
        var d = await App.MakeRecipe(sam, "D");
        foreach (var recipe in new[] { a, b, c })
            await App.Add(sam, cookbook, recipe);

        App.Clock.Set(Noon.AddMinutes(1));
        var removed = await App.Send<Result>(new RemoveRecipeFromCookbook(sam, cookbook.Id, b.Id));
        var afterRemoval = await App.OpenCookbookAsync(sam, cookbook);
        App.Clock.Set(Noon.AddMinutes(2));
        await App.Add(sam, cookbook, d);

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(afterRemoval.JoinTitles()).IsEqualTo("A, C");
        await Assert.That(afterRemoval.Cookbook.UpdatedAt).IsEqualTo(Noon.AddMinutes(1));
        await Assert
            .That((await App.OpenCookbookAsync(sam, cookbook)).JoinTitles())
            .IsEqualTo("A, C, D");
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, b.Id)
        );
        await Assert.That(of.Value).IsEmpty();
        var kept = await App.Send<Result<Recipe>>(new GetRecipe(sam, b.Id));
        await Assert.That(kept.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Removing_a_recipe_that_is_not_in_the_cookbook_changes_nothing_not_even_the_updated_time()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "A");
        var outside = await App.MakeRecipe(sam, "Outside");
        await App.Add(sam, cookbook, a);

        App.Clock.Set(Noon.AddMinutes(1));
        var notThere = await App.Send<Result>(
            new RemoveRecipeFromCookbook(sam, cookbook.Id, outside.Id)
        );

        await Assert.That(notThere.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.JoinTitles()).IsEqualTo("A");
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task The_order_can_be_set_is_kept_and_stamps_the_updated_time()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "A");
        var b = await App.MakeRecipe(sam, "B");
        var c = await App.MakeRecipe(sam, "C");
        foreach (var recipe in new[] { a, b, c })
            await App.Add(sam, cookbook, recipe);

        App.Clock.Set(Noon.AddMinutes(1));
        var ordered = await App.Send<Result>(
            new SetCookbookOrder(sam, cookbook.Id, [c.Id, a.Id, b.Id])
        );

        await Assert.That(ordered.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.JoinTitles()).IsEqualTo("C, A, B");
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon.AddMinutes(1));
    }

    [Test]
    public async Task An_order_that_is_not_exactly_the_cookbook_s_recipes_is_refused_and_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "A");
        var b = await App.MakeRecipe(sam, "B");
        var outside = await App.MakeRecipe(sam, "Outside");
        await App.Add(sam, cookbook, a);
        await App.Add(sam, cookbook, b);

        App.Clock.Set(Noon.AddMinutes(1));
        var refused = await App.Send<Result>(
            new SetCookbookOrder(sam, cookbook.Id, [b.Id, a.Id, outside.Id])
        );

        await Assert.That(refused.HasError<CookbookOrderMismatch>()).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.JoinTitles()).IsEqualTo("A, B");
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task A_cookbook_holds_at_most_five_hundred_recipes()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Everything");
        var last = await App.MakeRecipe(sam, "One too many");
        Recipe? first = null;
        for (var i = 0; i < CookbookRules.MaxRecipes; i++)
        {
            var recipe = await App.MakeRecipe(sam, $"Recipe {i}");
            first ??= recipe;
            await App.Add(sam, cookbook, recipe);
        }

        var full = await App.Add(sam, cookbook, last);
        var again = await App.Add(sam, cookbook, first!);

        await Assert.That(full.HasError<CookbookFull>()).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.Recipes.Count).IsEqualTo(500);
        await Assert.That(opened.Recipes[^1].Title).IsEqualTo("Recipe 499");
    }

    [Test]
    public async Task Deleting_a_recipe_takes_it_out_of_every_cookbook_and_leaves_the_order_of_the_rest()
    {
        var sam = await App.CreateHouseholdAsync();
        var weeknights = await App.MakeCookbook(sam, "Weeknights");
        var holidays = await App.MakeCookbook(sam, "Holidays");
        var rice = await App.MakeRecipe(sam, "Rice");
        var pie = await App.MakeRecipe(sam, "Pie");
        var beans = await App.MakeRecipe(sam, "Beans");
        foreach (var recipe in new[] { rice, pie, beans })
            await App.Add(sam, weeknights, recipe);
        await App.Add(sam, holidays, pie);

        var deleted = await App.Send<Result>(new DeleteRecipe(sam, pie.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert
            .That((await App.OpenCookbookAsync(sam, weeknights)).JoinTitles())
            .IsEqualTo("Rice, Beans");
        await Assert.That((await App.OpenCookbookAsync(sam, holidays)).Recipes).IsEmpty();
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => $"{c.Name}:{c.RecipeCount}"))
            .IsEquivalentTo(["Holidays:0", "Weeknights:2"], CollectionOrdering.Matching);
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, pie.Id)
        );
        await Assert.That(of.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task A_recipe_added_after_another_was_deleted_still_goes_last()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var first = await App.MakeRecipe(sam, "First");
        var gone = await App.MakeRecipe(sam, "Gone");
        // The one added after the deletion has the lower id, so an order that falls back on ids would put it before the last.
        var two = new[] { await App.MakeRecipe(sam, "X"), await App.MakeRecipe(sam, "Y") };
        var (next, last) = two[0].Id < two[1].Id ? (two[0], two[1]) : (two[1], two[0]);
        foreach (var recipe in new[] { first, gone, last })
            await App.Add(sam, cookbook, recipe);
        await App.Send<Result>(new DeleteRecipe(sam, gone.Id));

        await App.Add(sam, cookbook, next);

        await Assert
            .That((await App.OpenCookbookAsync(sam, cookbook)).Recipes.Select(r => r.Id))
            .IsEquivalentTo([first.Id, last.Id, next.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Deleting_a_cookbook_keeps_its_recipes_and_the_other_cookbooks()
    {
        var sam = await App.CreateHouseholdAsync();
        var weeknights = await App.MakeCookbook(sam, "Weeknights");
        var sundays = await App.MakeCookbook(sam, "Sundays");
        var pie = await App.MakeRecipe(sam, "Pie");
        await App.Add(sam, weeknights, pie);
        await App.Add(sam, sundays, pie);

        var deleted = await App.Send<Result>(new DeleteCookbook(sam, weeknights.Id));
        var again = await App.Send<Result>(new DeleteCookbook(sam, weeknights.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(again.HasError<NoSuchCookbook>()).IsTrue();
        var read = await App.Send<Result<CookbookContents>>(new GetCookbook(sam, weeknights.Id));
        await Assert.That(read.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => $"{c.Name}:{c.RecipeCount}"))
            .IsEquivalentTo(["Sundays:1"]);
        var recipe = await App.Send<Result<Recipe>>(new GetRecipe(sam, pie.Id));
        await Assert.That(recipe.IsSuccess).IsTrue();
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, pie.Id)
        );
        await Assert.That(of.Value.Select(c => c.Name)).IsEquivalentTo(["Sundays"]);
    }

    [Test]
    public async Task Renaming_and_describing_a_cookbook_stamps_the_updated_time_and_leaves_its_recipes_order_and_created_time_alone()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights", "Fast");
        var a = await App.MakeRecipe(sam, "A");
        var b = await App.MakeRecipe(sam, "B");
        await App.Add(sam, cookbook, b);
        await App.Add(sam, cookbook, a);

        App.Clock.Set(Noon.AddHours(2));
        var updated = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, cookbook.Id, "  Quick   dinners ", "")
        );

        await Assert.That(updated.Value.Name).IsEqualTo("Quick dinners");
        await Assert.That(updated.Value.Description).IsNull();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.Cookbook.Name).IsEqualTo("Quick dinners");
        await Assert.That(opened.Cookbook.Description).IsNull();
        await Assert.That(opened.Cookbook.CreatedAt).IsEqualTo(Noon);
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon.AddHours(2));
        await Assert.That(opened.JoinTitles()).IsEqualTo("B, A");
    }

    [Test]
    public async Task A_cookbook_that_does_not_exist_is_not_found_for_every_use()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.MakeRecipe(sam, "Pie");
        var missing = Guid.NewGuid();

        var results = new[]
        {
            (await App.Send<Result<CookbookContents>>(new GetCookbook(sam, missing))).ToResult(),
            (
                await App.Send<Result<CookbookListing>>(new UpdateCookbook(sam, missing, "x", null))
            ).ToResult(),
            await App.Send<Result>(new DeleteCookbook(sam, missing)),
            await App.Send<Result>(new AddRecipeToCookbook(sam, missing, pie.Id)),
            await App.Send<Result>(new RemoveRecipeFromCookbook(sam, missing, pie.Id)),
            await App.Send<Result>(new SetCookbookOrder(sam, missing, [])),
        };

        foreach (var result in results)
            await Assert.That(result.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(await App.ListCookbooksAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_cannot_be_added_and_has_no_cookbooks_to_list()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var missing = Guid.NewGuid();

        App.Clock.Set(Noon.AddMinutes(1));
        var added = await App.Send<Result>(new AddRecipeToCookbook(sam, cookbook.Id, missing));
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam, missing)
        );

        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(of.HasError<NoSuchRecipe>()).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.Recipes).IsEmpty();
        await Assert.That(opened.Cookbook.UpdatedAt).IsEqualTo(Noon);
    }
}
