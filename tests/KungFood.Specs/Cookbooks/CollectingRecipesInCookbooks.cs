using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;

namespace KungFood.Specs.Cookbooks;

public class CollectingRecipesInCookbooks
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    internal static async Task<Recipe> MakeRecipe(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params string[] tags
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(who.Caller, title, [], [], Facts: new RecipeFactsDraft(Tags: tags))
            )
        ).Value;

    internal static async Task<Cookbook> MakeCookbook(
        SpecSystem system,
        SignedUpAccount who,
        string name,
        string? description = null
    ) =>
        (
            await system.Send<Result<Cookbook>>(new CreateCookbook(who.Caller, name, description))
        ).Value;

    internal static Task<Result> Add(
        SpecSystem system,
        SignedUpAccount who,
        Cookbook cookbook,
        Recipe recipe
    ) => system.Send<Result>(new AddRecipeToCookbook(who.Caller, cookbook.Id, recipe.Id));

    internal static async Task<CookbookContents> Opened(
        SpecSystem system,
        SignedUpAccount who,
        Cookbook cookbook
    ) =>
        (
            await system.Send<Result<CookbookContents>>(new GetCookbook(who.Caller, cookbook.Id))
        ).Value;

    private static string Titles(CookbookContents contents) =>
        string.Join(", ", contents.Recipes.Select(r => r.Title));

    [Test]
    public async Task A_new_cookbook_is_listed_with_no_recipes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await MakeCookbook(system, sam, "Weeknights", "Done in thirty minutes");

        var listed = await system.Send<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(sam.Caller)
        );
        await Assert.That(listed.Count).IsEqualTo(1);
        await Assert.That(listed[0].Id).IsEqualTo(made.Id);
        await Assert.That(listed[0].Name).IsEqualTo("Weeknights");
        await Assert.That(listed[0].Description).IsEqualTo("Done in thirty minutes");
        await Assert.That(listed[0].RecipeCount).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_added_to_a_cookbook_is_listed_by_it_and_the_recipe_knows_the_cookbook()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var chili = await MakeRecipe(system, sam, "Chili", "spicy");

        var added = await Add(system, sam, cookbook, chili);

        await Assert.That(added.IsSuccess).IsTrue();
        var opened = await Opened(system, sam, cookbook);
        await Assert.That(opened.Recipes.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
        await Assert.That(opened.Recipes[0].Tags).IsEquivalentTo(["spicy"]);
        var of = await system.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam.Caller, chili.Id)
        );
        await Assert.That(of.Value.Select(c => c.Name)).IsEquivalentTo(["Weeknights"]);
        var listed = await system.Send<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(sam.Caller)
        );
        await Assert.That(listed[0].RecipeCount).IsEqualTo(1);
    }

    [Test]
    public async Task Recipes_are_added_at_the_end_and_adding_one_already_there_changes_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var a = await MakeRecipe(system, sam, "Ants on a log");
        var b = await MakeRecipe(system, sam, "Beans");
        var c = await MakeRecipe(system, sam, "Chili");

        await Add(system, sam, cookbook, b);
        await Add(system, sam, cookbook, c);
        await Add(system, sam, cookbook, a);
        var again = await Add(system, sam, cookbook, b);

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert
            .That(Titles(await Opened(system, sam, cookbook)))
            .IsEqualTo("Beans, Chili, Ants on a log");
    }

    [Test]
    public async Task A_recipe_can_be_in_many_cookbooks()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var weeknights = await MakeCookbook(system, sam, "Weeknights");
        var holidays = await MakeCookbook(system, sam, "Holidays");
        var pie = await MakeRecipe(system, sam, "Pie");

        await Add(system, sam, weeknights, pie);
        await Add(system, sam, holidays, pie);

        var of = await system.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam.Caller, pie.Id)
        );
        await Assert.That(of.Value.Select(c => c.Name)).IsEquivalentTo(["Holidays", "Weeknights"]);
    }

    [Test]
    public async Task Removing_a_recipe_closes_the_gap_keeps_the_recipe_and_removing_one_not_there_changes_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var a = await MakeRecipe(system, sam, "A");
        var b = await MakeRecipe(system, sam, "B");
        var c = await MakeRecipe(system, sam, "C");
        var outside = await MakeRecipe(system, sam, "Outside");
        foreach (var recipe in new[] { a, b, c })
            await Add(system, sam, cookbook, recipe);

        var removed = await system.Send<Result>(
            new RemoveRecipeFromCookbook(sam.Caller, cookbook.Id, b.Id)
        );
        var notThere = await system.Send<Result>(
            new RemoveRecipeFromCookbook(sam.Caller, cookbook.Id, outside.Id)
        );

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(notThere.IsSuccess).IsTrue();
        await Assert.That(Titles(await Opened(system, sam, cookbook))).IsEqualTo("A, C");
        var recipes = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(sam.Caller, null, null)
            )
        ).Value;
        await Assert.That(recipes.Count).IsEqualTo(4);
    }

    [Test]
    public async Task The_order_can_be_set_and_is_kept()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var a = await MakeRecipe(system, sam, "A");
        var b = await MakeRecipe(system, sam, "B");
        var c = await MakeRecipe(system, sam, "C");
        foreach (var recipe in new[] { a, b, c })
            await Add(system, sam, cookbook, recipe);

        var ordered = await system.Send<Result>(
            new SetCookbookOrder(sam.Caller, cookbook.Id, [c.Id, a.Id, b.Id])
        );

        await Assert.That(ordered.IsSuccess).IsTrue();
        await Assert.That(Titles(await Opened(system, sam, cookbook))).IsEqualTo("C, A, B");
    }

    [Test]
    [Arguments("missing")]
    [Arguments("extra")]
    [Arguments("unknown")]
    [Arguments("repeated")]
    public async Task An_order_that_is_not_exactly_the_cookbook_s_recipes_is_refused_and_changes_nothing(
        string kind
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var a = await MakeRecipe(system, sam, "A");
        var b = await MakeRecipe(system, sam, "B");
        var outside = await MakeRecipe(system, sam, "Outside");
        await Add(system, sam, cookbook, a);
        await Add(system, sam, cookbook, b);
        IReadOnlyList<Guid> proposed = kind switch
        {
            "missing" => [b.Id],
            "extra" => [b.Id, a.Id, outside.Id],
            "unknown" => [b.Id, Guid.NewGuid()],
            _ => [b.Id, b.Id],
        };

        var refused = await system.Send<Result>(
            new SetCookbookOrder(sam.Caller, cookbook.Id, proposed)
        );

        await Assert.That(refused.HasError<CookbookOrderMismatch>()).IsTrue();
        await Assert.That(Titles(await Opened(system, sam, cookbook))).IsEqualTo("A, B");
    }

    [Test]
    public async Task A_cookbook_holds_at_most_five_hundred_recipes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Everything");
        var last = await MakeRecipe(system, sam, "One too many");
        for (var i = 0; i < CookbookRules.MaxRecipes; i++)
            await Add(system, sam, cookbook, await MakeRecipe(system, sam, $"Recipe {i}"));

        var full = await Add(system, sam, cookbook, last);
        var existing = (await Opened(system, sam, cookbook)).Recipes[0];
        var again = await system.Send<Result>(
            new AddRecipeToCookbook(sam.Caller, cookbook.Id, existing.Id)
        );

        await Assert.That(full.HasError<CookbookFull>()).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That((await Opened(system, sam, cookbook)).Recipes.Count).IsEqualTo(500);
    }

    [Test]
    public async Task Deleting_a_recipe_removes_it_from_every_cookbook()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var weeknights = await MakeCookbook(system, sam, "Weeknights");
        var holidays = await MakeCookbook(system, sam, "Holidays");
        var pie = await MakeRecipe(system, sam, "Pie");
        var rice = await MakeRecipe(system, sam, "Rice");
        foreach (var cookbook in new[] { weeknights, holidays })
            await Add(system, sam, cookbook, pie);
        await Add(system, sam, weeknights, rice);

        var deleted = await system.Send<Result>(new DeleteRecipe(sam.Caller, pie.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(Titles(await Opened(system, sam, weeknights))).IsEqualTo("Rice");
        await Assert.That((await Opened(system, sam, holidays)).Recipes).IsEmpty();
        var listed = await system.Send<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(sam.Caller)
        );
        await Assert
            .That(listed.Select(c => $"{c.Name}:{c.RecipeCount}"))
            .IsEquivalentTo(["Holidays:0", "Weeknights:1"]);
    }

    [Test]
    public async Task Deleting_a_cookbook_keeps_its_recipes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var pie = await MakeRecipe(system, sam, "Pie");
        await Add(system, sam, cookbook, pie);

        var deleted = await system.Send<Result>(new DeleteCookbook(sam.Caller, cookbook.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        var read = await system.Send<Result<CookbookContents>>(
            new GetCookbook(sam.Caller, cookbook.Id)
        );
        await Assert.That(read.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That(
                (await system.Send<IReadOnlyList<CookbookListing>>(new ListCookbooks(sam.Caller)))
            )
            .IsEmpty();
        var recipe = await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, pie.Id));
        await Assert.That(recipe.IsSuccess).IsTrue();
        var of = await system.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam.Caller, pie.Id)
        );
        await Assert.That(of.Value).IsEmpty();
    }

    [Test]
    public async Task Renaming_and_describing_a_cookbook_leaves_its_recipes_and_order_alone()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights", "Fast");
        var a = await MakeRecipe(system, sam, "A");
        var b = await MakeRecipe(system, sam, "B");
        await Add(system, sam, cookbook, b);
        await Add(system, sam, cookbook, a);

        var updated = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(sam.Caller, cookbook.Id, "  Quick   dinners ", "")
        );

        await Assert.That(updated.Value.Name).IsEqualTo("Quick dinners");
        await Assert.That(updated.Value.Description).IsNull();
        var opened = await Opened(system, sam, cookbook);
        await Assert.That(opened.Cookbook.Name).IsEqualTo("Quick dinners");
        await Assert.That(Titles(opened)).IsEqualTo("B, A");
    }

    [Test]
    public async Task A_cookbook_that_does_not_exist_is_not_found_for_every_use()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await MakeRecipe(system, sam, "Pie");
        var missing = Guid.NewGuid();

        var updated = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(sam.Caller, missing, "x", null)
        );
        var results = new[]
        {
            await system.Send<Result>(new DeleteCookbook(sam.Caller, missing)),
            await system.Send<Result>(new AddRecipeToCookbook(sam.Caller, missing, pie.Id)),
            await system.Send<Result>(new RemoveRecipeFromCookbook(sam.Caller, missing, pie.Id)),
            await system.Send<Result>(new SetCookbookOrder(sam.Caller, missing, [])),
            updated.ToResult(),
        };

        foreach (var result in results)
            await Assert.That(result.HasError<NoSuchCookbook>()).IsTrue();
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_cannot_be_added_and_has_no_cookbooks_to_list()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var cookbook = await MakeCookbook(system, sam, "Weeknights");
        var missing = Guid.NewGuid();

        var added = await system.Send<Result>(
            new AddRecipeToCookbook(sam.Caller, cookbook.Id, missing)
        );
        var of = await system.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(sam.Caller, missing)
        );

        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(of.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await Opened(system, sam, cookbook)).Recipes).IsEmpty();
    }
}
