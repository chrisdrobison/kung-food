using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Eaters;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.RecipeComments;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Archives;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookLog;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.CookbookSharing;

/// <summary>What the list of a shared cookbook says of it and of each recipe (issue 587): A has it, B reads, C is a stranger.</summary>
public class MarkingTheRecipesOfASharedCookbook
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private void Tick() => App.Clock.Advance(TimeSpan.FromMinutes(1));

    private async Task<Recipe> MakeRecipeWithLinesAsync(
        Caller who,
        string title,
        params IngredientLineInput[] lines
    ) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(who, title, [new IngredientGroupInput(null, lines)], [])
            )
        ).Value;

    private static IngredientLineInput MakeLine(string food, Guid? subRecipeId = null) =>
        new(food, null, null, null, food, null, SubRecipeId: subRecipeId);

    private async Task<Eater> AddEaterAvoidingCilantroAsync(Caller who, string name)
    {
        var eater = await App.AddEater(who, name);
        return (
            await App.Send<Result<Eater>>(
                new SetEaterFoods(who, eater.Id, [new("cilantro", FoodExclusionKind.Avoids)])
            )
        ).Value;
    }

    private async Task<SharedRecipeMarks> ReadMarksAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe
    ) => (await App.ReadAsync(who, cookbook)).Marks[recipe.Id];

    private async Task<Recipe> SaveCopyAsync(Caller who, Cookbook cookbook, Recipe recipe) =>
        (
            await App.Send<Result<Recipe>>(new SaveCopyOfSharedRecipe(who, cookbook.Id, recipe.Id))
        ).Value;

    /// <summary>Adds another member with an account to the caller's household.</summary>
    private async Task<Caller> AddColleagueAsync(Caller who)
    {
        var account = Guid.NewGuid();
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "WITH a AS (INSERT INTO \"Accounts\" (\"Id\", \"Email\", \"DisplayName\") VALUES (@account, @email, 'Colleague')) INSERT INTO \"HouseholdMembers\" (\"HouseholdId\", \"AccountId\", \"Role\") VALUES (@household, @account, 'Member')",
            ("household", who.HouseholdId),
            ("account", account),
            ("email", $"{account}@example.test")
        );
        return new Caller(account, who.HouseholdId);
    }

    [Test]
    public async Task A_reader_sees_the_colour_and_the_cover_the_shelf_shows_and_a_stranger_sees_no_cookbook()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var stranger = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Rust", "Pie");
        var stew = await App.MakeRecipe(a, "Stew");
        await App.Add(a, cookbook, stew);
        await App.Send<Result>(new SetCookbookCover(a, cookbook.Id, stew.Id));
        await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(a, cookbook.Id, "Rust", null, CookbookColour.Rust)
        );

        var read = await App.ReadAsync(b, cookbook);
        var listed = (
            await App.Send<IReadOnlyList<SharedCookbookListing>>(new ListSharedCookbooks(b))
        ).Single();
        var refused = await App.Send<Result<SharedCookbookContents>>(
            new GetSharedCookbook(stranger, cookbook.Id)
        );

        await Assert.That(read.Colour).IsEqualTo(CookbookColour.Rust);
        await Assert.That(read.Cover).IsEqualTo(listed.Cover);
        await Assert.That(read.Cover!.RecipeId).IsEqualTo(stew.Id);
        await Assert.That(refused.Errors.Single()).IsTypeOf<NoSuchCookbook>();
    }

    [Test]
    public async Task A_recipe_names_only_the_readers_eaters_for_the_foods_of_its_own_lines_as_the_recipe_itself_does()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var robin = await AddEaterAvoidingCilantroAsync(b, "Robin");
        await AddEaterAvoidingCilantroAsync(a, "Kim");
        var salsa = await MakeRecipeWithLinesAsync(a, "Salsa", MakeLine("cilantro"));
        var tacos = await MakeRecipeWithLinesAsync(a, "Tacos", MakeLine("cilantro"));
        var bowl = await MakeRecipeWithLinesAsync(a, "Bowl", MakeLine("salsa", salsa.Id));
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        await App.Add(a, cookbook, tacos);
        await App.Add(a, cookbook, bowl);
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook));

        var listed = await ReadMarksAsync(b, cookbook, tacos);
        var opened = (
            await App.Send<Result<Recipe>>(new GetSharedRecipe(b, cookbook.Id, tacos.Id))
        ).Value;
        var linked = await ReadMarksAsync(b, cookbook, bowl);

        await Assert
            .That(listed.FoodConflicts.Select(c => (c.EaterId, c.FoodId)))
            .IsEquivalentTo([(robin.Id, "cilantro")]);
        await Assert
            .That(listed.FoodConflicts.Single().LineIds)
            .IsEquivalentTo(opened.FoodConflicts!.Single().LineIds);
        await Assert.That(linked.FoodConflicts).IsEmpty();
    }

    [Test]
    public async Task A_recipe_counts_its_comments_in_this_cookbook_alone_for_a_household_that_only_reads_too()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights");
        var other = await App.MakeCookbook(a, "Sundays");
        var pie = await App.MakeRecipe(a, "Pie");
        var stew = await App.MakeRecipe(a, "Stew");
        await App.Add(a, cookbook, pie);
        await App.Add(a, cookbook, stew);
        await App.Add(a, other, pie);
        foreach (var (where, text) in new[] { (cookbook, "One"), (cookbook, "Two"), (other, "No") })
            await App.Send<Result<RecipeCommentView>>(
                new CommentOnRecipe(a, where.Id, pie.Id, text)
            );

        var read = await App.ReadAsync(b, cookbook);

        await Assert.That(read.Marks[pie.Id].CommentCount).IsEqualTo(2);
        await Assert.That(read.Marks[stew.Id].CommentCount).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_added_after_the_household_accepted_is_new_for_each_person_until_that_person_has_looked()
    {
        App.Clock.Set(Start);
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var colleague = await AddColleagueAsync(b);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var before = await App.MakeRecipe(a, "Pie");
        await App.Add(a, cookbook, before);
        Tick();
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook));
        Tick();
        var added = await App.MakeRecipe(a, "Stew");
        await App.Add(a, cookbook, added);
        Tick();
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(a, before.Id, before.Version, "Apple pie", [], [])
        );
        await App.Send<Result<RecipeCommentView>>(
            new CommentOnRecipe(a, cookbook.Id, before.Id, "Good.")
        );

        var first = await App.ReadAsync(b, cookbook);
        var again = await App.ReadAsync(b, cookbook);
        var newest = (
            await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
                new GetCookbookActivity(b, cookbook.Id)
            )
        ).Value.Max(e => e.Entry.At);
        await App.Send<Result>(new MarkCookbookActivitySeen(b, cookbook.Id, newest));

        await Assert.That(first.Marks[added.Id].IsNew).IsTrue();
        await Assert.That(first.Marks[before.Id].IsNew).IsFalse();
        await Assert.That(again.Marks[added.Id].IsNew).IsTrue();
        await Assert.That((await ReadMarksAsync(b, cookbook, added)).IsNew).IsFalse();
        await Assert.That((await ReadMarksAsync(colleague, cookbook, added)).IsNew).IsTrue();
    }

    [Test]
    public async Task A_recipe_points_to_the_reading_households_newest_copy_and_never_to_anothers()
    {
        App.Clock.Set(Start);
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights");
        await App.AcceptAsync(c, await App.LinkAsync(a, cookbook));
        var pie = await App.MakeRecipe(a, "Pie");
        await App.Add(a, cookbook, pie);
        await SaveCopyAsync(c, cookbook, pie);

        var none = await ReadMarksAsync(b, cookbook, pie);
        Tick();
        var first = await SaveCopyAsync(b, cookbook, pie);
        var one = await ReadMarksAsync(b, cookbook, pie);
        Tick();
        var second = await SaveCopyAsync(b, cookbook, pie);
        var two = await ReadMarksAsync(b, cookbook, pie);
        await App.Send<Result>(new DeleteRecipe(b, second.Id));
        var back = await ReadMarksAsync(b, cookbook, pie);
        await App.Send<Result>(new DeleteRecipe(b, first.Id));
        var gone = await ReadMarksAsync(b, cookbook, pie);

        await Assert.That(none.SavedAs).IsNull();
        await Assert.That(one.SavedAs).IsEqualTo(first.Id);
        await Assert.That(two.SavedAs).IsEqualTo(second.Id);
        await Assert.That(back.SavedAs).IsEqualTo(first.Id);
        await Assert.That(gone.SavedAs).IsNull();
    }
}
