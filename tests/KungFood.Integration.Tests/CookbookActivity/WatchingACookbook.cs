using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.RecipeComments;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Archives;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.CookbookActivity;

/// <summary>Cookbook activity and what is new (issue 374): A owns, B reads, C is a stranger.</summary>
public class WatchingACookbook
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    /// <summary>Advances the test clock one minute.</summary>
    private void Tick() => App.Clock.Advance(TimeSpan.FromMinutes(1));

    /// <summary>Shares A's cookbook with B and advances the clock two minutes.</summary>
    private async Task<(Cookbook Cookbook, Recipe Pie)> ShareAsync(
        Caller a,
        Caller b,
        CookbookShareRole role
    )
    {
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var pie = await App.MakeRecipe(a, "Pie");
        await App.Add(a, cookbook, pie);
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, role));
        return (cookbook, pie);
    }

    private async Task<IReadOnlyList<CookbookActivityEntryView>> ListActivityAsync(
        Caller who,
        Cookbook cookbook
    ) =>
        (
            await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
                new GetCookbookActivity(who, cookbook.Id)
            )
        ).Value;

    private async Task<int?> CountNewActivityAsync(Caller who, Cookbook cookbook) =>
        (await App.Send<IReadOnlyList<CookbookActivityCount>>(new CountNewCookbookActivity(who)))
            .FirstOrDefault(c => c.CookbookId == cookbook.Id)
            ?.NewCount;

    private Task<Result> MarkSeen(Caller who, Cookbook cookbook, DateTimeOffset through) =>
        App.Send<Result>(new MarkCookbookActivitySeen(who, cookbook.Id, through));

    private async Task CommentOnSharedRecipeAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe,
        string text
    )
    {
        await App.Send<Result<RecipeCommentView>>(
            new CommentOnSharedRecipe(who, cookbook.Id, recipe.Id, text)
        );
    }

    private async Task CommentOnOwnRecipeAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe,
        string text
    )
    {
        await App.Send<Result<RecipeCommentView>>(
            new CommentOnRecipe(who, cookbook.Id, recipe.Id, text)
        );
    }

    private async Task<Recipe> EditSharedRecipeAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe,
        string title
    )
    {
        return (
            await App.Send<Result<Recipe>>(
                new UpdateSharedRecipe(who, cookbook.Id, recipe.Id, recipe.Version, title, [], [])
            )
        ).Value;
    }

    private async Task<Recipe> EditOwnRecipeAsync(Caller who, Recipe recipe, string title)
    {
        return (
            await App.Send<Result<Recipe>>(
                new UpdateRecipe(who, recipe.Id, recipe.Version, title, [], [])
            )
        ).Value;
    }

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
    public async Task One_A_comment_by_a_household_that_may_comment_is_new_for_the_household_that_has_the_cookbook_with_who_wrote_what()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        App.Clock.Set(Start.AddMinutes(2));

        Tick();
        await CommentOnSharedRecipeAsync(b, cookbook, pie, "Needs more salt.");

        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsEqualTo(1);
        var entry = (await ListActivityAsync(a, cookbook)).Single(e =>
            e.Entry.Kind == CookbookActivityKind.Commented
        );
        await Assert.That(entry.PersonName).IsEqualTo("B");
        await Assert.That(entry.HouseholdName).IsEqualTo("B");
        await Assert.That(entry.Entry.RecipeId).IsEqualTo(pie.Id);
        await Assert.That(entry.Entry.RecipeTitle).IsEqualTo("Pie");
        await Assert.That(entry.Entry.Comment).IsEqualTo("Needs more salt.");
        await Assert.That(entry.IsNew).IsTrue();
    }

    [Test]
    public async Task Two_A_save_by_a_household_that_may_edit_is_a_change_by_that_person_from_that_household_and_new()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Editor);
        App.Clock.Set(Start.AddMinutes(2));

        Tick();
        var saved = await EditSharedRecipeAsync(b, cookbook, pie, "Leek pie");

        var entries = await ListActivityAsync(a, cookbook);
        var changed = entries.Single(e => e.Entry.Kind == CookbookActivityKind.Changed);
        await Assert.That(changed.PersonName).IsEqualTo("B");
        await Assert.That(changed.HouseholdName).IsEqualTo("B");
        await Assert.That(changed.Entry.RecipeTitle).IsEqualTo("Leek pie");
        await Assert.That(changed.Entry.At).IsEqualTo(saved.UpdatedAt);
        await Assert.That(changed.IsNew).IsTrue();
        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsEqualTo(1);
    }

    [Test]
    public async Task Three_A_recipe_the_owner_adds_is_new_for_the_reader_and_listed_but_not_new_for_the_owner()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, _) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));
        var soup = await App.MakeRecipe(a, "Soup");

        await App.Add(a, cookbook, soup);

        var forReader = (await ListActivityAsync(b, cookbook)).Single();
        await Assert.That(forReader.Entry.Kind).IsEqualTo(CookbookActivityKind.Added);
        await Assert.That(forReader.Entry.RecipeTitle).IsEqualTo("Soup");
        await Assert.That(forReader.PersonName).IsEqualTo("A");
        await Assert.That(forReader.HouseholdName).IsEqualTo("A");
        await Assert.That(forReader.IsNew).IsTrue();
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(1);
        var added = (await ListActivityAsync(a, cookbook))
            .Where(e => e.Entry.Kind == CookbookActivityKind.Added)
            .ToList();
        await Assert.That(added.Select(e => e.Entry.RecipeTitle)).Contains("Soup");
        await Assert.That(added.Any(e => e.IsNew)).IsFalse();
        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsEqualTo(0);
    }

    [Test]
    public async Task Four_What_one_member_has_looked_at_is_still_new_for_another_member_of_the_household()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var colleague = await AddColleagueAsync(b);
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Lovely.");
        var newest = (await ListActivityAsync(b, cookbook)).Max(e => e.Entry.At);

        await MarkSeen(b, cookbook, newest);

        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(0);
        await Assert.That(await CountNewActivityAsync(colleague, cookbook)).IsEqualTo(1);
        await Assert.That((await ListActivityAsync(colleague, cookbook)).Single().IsNew).IsTrue();
    }

    [Test]
    public async Task Five_After_looking_only_what_happens_later_is_new()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "First.");
        await MarkSeen(b, cookbook, (await ListActivityAsync(b, cookbook)).Max(e => e.Entry.At));

        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Second.");

        var entries = await ListActivityAsync(b, cookbook);
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(1);
        await Assert.That(entries.Single(e => e.IsNew).Entry.Comment).IsEqualTo("Second.");
        await Assert.That(entries.Count(e => !e.IsNew)).IsEqualTo(1);
    }

    [Test]
    public async Task Six_What_happened_before_the_share_was_accepted_is_for_the_owner_only()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var pie = await App.MakeRecipe(a, "Pie");
        await App.Add(a, cookbook, pie);
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Before.");
        App.Clock.Advance(TimeSpan.FromMinutes(5));
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook));

        await Assert.That(await ListActivityAsync(b, cookbook)).IsEmpty();
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(0);
        await Assert.That((await ListActivityAsync(a, cookbook)).Count).IsEqualTo(2);
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "After.");
        await Assert
            .That((await ListActivityAsync(b, cookbook)).Select(e => e.Entry.Comment!))
            .IsEquivalentTo(["After."]);
    }

    [Test]
    public async Task Eight_A_change_made_before_the_recipe_was_added_to_the_cookbook_is_not_in_its_activity()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var pie = await App.MakeRecipe(a, "Pie");
        Tick();
        var edited = await EditOwnRecipeAsync(a, pie, "Leek pie");
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        await App.Add(a, cookbook, edited);

        await Assert
            .That((await ListActivityAsync(a, cookbook)).Select(e => e.Entry.Kind))
            .IsEquivalentTo([CookbookActivityKind.Added]);

        Tick();
        await EditOwnRecipeAsync(a, edited, "Leek and potato pie");

        await Assert
            .That((await ListActivityAsync(a, cookbook)).Select(e => e.Entry.Kind))
            .IsEquivalentTo([CookbookActivityKind.Changed, CookbookActivityKind.Added]);
    }

    [Test]
    public async Task Nine_Renaming_a_tag_across_recipes_adds_no_activity()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var pie = await App.MakeRecipe(a, "Pie", "dinner");
        await App.Add(a, cookbook, pie);
        App.Clock.Advance(TimeSpan.FromMinutes(1));

        var renamed = await App.Send<Result<RecipeTagCount>>(new RenameTag(a, "dinner", "supper"));

        await Assert.That(renamed.IsSuccess).IsTrue();
        await Assert
            .That((await ListActivityAsync(a, cookbook)).Select(e => e.Entry.Kind))
            .IsEquivalentTo([CookbookActivityKind.Added]);
    }

    [Test]
    public async Task Ten_A_deleted_comment_is_gone_from_the_activity_and_so_is_every_entry_of_a_recipe_taken_out()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        App.Clock.Set(Start.AddMinutes(2));
        var soup = await App.MakeRecipe(a, "Soup");
        await App.Add(a, cookbook, soup);
        Tick();
        await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.");
        Tick();
        await CommentOnSharedRecipeAsync(b, cookbook, soup, "Also mine.");
        var comment = (
            await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
                new ListSharedRecipeComments(b, cookbook.Id, pie.Id)
            )
        ).Value.Single();

        await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, pie.Id, comment.Comment.Id)
        );

        await Assert
            .That(
                (await ListActivityAsync(b, cookbook))
                    .Where(e => e.Entry.Kind == CookbookActivityKind.Commented)
                    .Select(e => e.Entry.Comment!)
            )
            .IsEquivalentTo(["Also mine."]);

        await App.Send<Result>(new RemoveRecipeFromCookbook(a, cookbook.Id, soup.Id));

        await Assert.That(await ListActivityAsync(b, cookbook)).IsEmpty();
        await Assert
            .That((await ListActivityAsync(a, cookbook)).Select(e => e.Entry.RecipeTitle))
            .IsEquivalentTo(["Pie"]);
    }

    [Test]
    public async Task Eleven_The_count_is_over_the_fifty_entries_the_list_shows()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        App.Clock.Set(Start.AddMinutes(2));

        for (var i = 0; i < 55; i++)
        {
            Tick();
            await CommentOnSharedRecipeAsync(b, cookbook, pie, $"No. {i}");
        }

        await Assert
            .That(await CountNewActivityAsync(a, cookbook))
            .IsEqualTo(CookbookActivityRules.MaxEntries);
    }

    [Test]
    public async Task Twelve_A_household_without_a_share_or_whose_share_ended_is_told_there_is_no_such_cookbook_and_has_no_count()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var (cookbook, _) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));

        var strangerReads = await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
            new GetCookbookActivity(c, cookbook.Id)
        );
        var strangerMarks = await MarkSeen(c, cookbook, Start);

        await Assert.That(strangerReads.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(strangerMarks.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(await CountNewActivityAsync(c, cookbook)).IsNull();
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(0);

        var share = (await App.ListSharesAsync(a, cookbook)).Single(s => s.AcceptedAt is not null);
        await App.Send<Result>(new EndCookbookShare(a, cookbook.Id, share.Id));

        var afterwards = await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
            new GetCookbookActivity(b, cookbook.Id)
        );
        await Assert.That(afterwards.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That((await MarkSeen(b, cookbook, Start)).HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsNull();
        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsNull();
    }

    [Test]
    public async Task Thirteen_A_cookbook_nobody_else_has_is_not_among_the_counts_but_its_own_household_reads_its_activity()
    {
        var a = await App.CreateHouseholdAsync();
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        await App.Add(a, cookbook, await App.MakeRecipe(a, "Pie"));

        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsNull();
        await Assert.That((await ListActivityAsync(a, cookbook)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_cookbook_another_household_has_accepted_is_counted_for_its_owner_with_zero_when_nothing_is_new()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, _) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));

        await Assert.That(await CountNewActivityAsync(a, cookbook)).IsEqualTo(0);
        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(0);
    }

    [Test]
    public async Task A_mark_never_moves_back_whatever_its_offset_and_a_time_in_the_future_counts_as_now()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        App.Clock.Set(Start.AddMinutes(2));
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "First.");
        var first = (await ListActivityAsync(b, cookbook)).Max(e => e.Entry.At);
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Second.");
        var second = (await ListActivityAsync(b, cookbook)).Max(e => e.Entry.At);

        await MarkSeen(b, cookbook, second);
        await MarkSeen(b, cookbook, first.ToOffset(TimeSpan.FromHours(2)));

        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(0);

        await MarkSeen(b, cookbook, App.Clock.GetUtcNow().AddDays(1));
        Tick();
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Third.");

        await Assert.That(await CountNewActivityAsync(b, cookbook)).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_put_back_by_an_archive_restore_makes_no_added_entry()
    {
        var (a, restoring) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Start);
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        await App.Add(a, cookbook, await App.MakeRecipe(a, "Pie"));
        var zip = ArchiveFiles.Zip(await App.Download(a));

        await App.BringInArchiveAsync(restoring, zip);

        var restored = (await App.ListCookbooksAsync(restoring)).Single();
        await Assert.That(restored.RecipeCount).IsEqualTo(1);
        var activity = await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
            new GetCookbookActivity(restoring, restored.Id)
        );
        await Assert.That(activity.Value).IsEmpty();
    }
}
