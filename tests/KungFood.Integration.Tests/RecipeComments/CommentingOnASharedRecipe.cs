using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.RecipeComments;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.RecipeComments;

/// <summary>Comments on a shared recipe (issue 372): A owns, B reads, C is a stranger.</summary>
public class CommentingOnASharedRecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Cookbook Cookbook, Recipe Pie)> ShareAsync(
        Caller a,
        Caller b,
        CookbookShareRole role,
        string cookbookName = "Weeknights"
    )
    {
        var cookbook = await App.MakeCookbook(a, cookbookName);
        var pie = await App.MakeRecipe(a, "Pie");
        await App.Add(a, cookbook, pie);
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, role));
        return (cookbook, pie);
    }

    private Task<Result<RecipeCommentView>> CommentOnSharedRecipeAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe,
        string text
    ) =>
        App.Send<Result<RecipeCommentView>>(
            new CommentOnSharedRecipe(who, cookbook.Id, recipe.Id, text)
        );

    private Task<Result<RecipeCommentView>> CommentOnOwnRecipeAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe,
        string text
    ) =>
        App.Send<Result<RecipeCommentView>>(new CommentOnRecipe(who, cookbook.Id, recipe.Id, text));

    private async Task<IReadOnlyList<RecipeCommentView>> ListSharedCommentsAsync(
        Caller who,
        Cookbook cookbook,
        Recipe recipe
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
                new ListSharedRecipeComments(who, cookbook.Id, recipe.Id)
            )
        ).Value;

    private async Task<IReadOnlyList<RecipeConversation>> ListOwnCommentsAsync(
        Caller who,
        Recipe recipe
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeConversation>>>(
                new ListRecipeComments(who, recipe.Id)
            )
        ).Value;

    private static string[] GetTexts(IEnumerable<RecipeCommentView> views) =>
        [.. views.Select(v => v.Comment.Text)];

    [Test]
    public async Task One_A_household_that_comments_is_read_by_the_household_that_has_the_cookbook_with_the_name_of_the_writer_and_their_household()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);

        var written = await CommentOnSharedRecipeAsync(b, cookbook, pie, "Needs more salt.");

        await Assert.That(written.IsSuccess).IsTrue();
        var seen = (await ListOwnCommentsAsync(a, pie)).Single();
        await Assert.That(seen.CookbookId).IsEqualTo(cookbook.Id);
        await Assert.That(seen.CookbookName).IsEqualTo("Weeknights");
        var comment = seen.Comments.Single();
        await Assert.That(comment.Comment.Text).IsEqualTo("Needs more salt.");
        await Assert.That(comment.WriterName).IsEqualTo("B");
        await Assert.That(comment.HouseholdName).IsEqualTo("B");
        await Assert.That(comment.CanDelete).IsTrue();
    }

    [Test]
    public async Task Two_What_the_household_that_has_the_cookbook_writes_is_read_by_the_one_that_reads_it_oldest_first()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);

        App.Clock.Set(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "First.");
        App.Clock.Advance(TimeSpan.FromMinutes(5));
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Second.");

        var read = await ListSharedCommentsAsync(b, cookbook, pie);

        await Assert
            .That(GetTexts(read))
            .IsEquivalentTo(["First.", "Second."], CollectionOrdering.Matching);
        await Assert.That(read.All(v => v.WriterName == "A" && v.HouseholdName == "A")).IsTrue();
        await Assert.That(read.Any(v => v.CanDelete)).IsFalse();
    }

    [Test]
    public async Task Three_A_household_that_only_reads_reads_the_comments_and_one_it_sends_is_refused_and_not_saved()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        await CommentOnOwnRecipeAsync(a, cookbook, pie, "Lovely.");

        var refused = await CommentOnSharedRecipeAsync(b, cookbook, pie, "Me too.");

        await Assert.That(refused.HasError<CommentsNotAllowed>()).IsTrue();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["Lovely."]);
        await Assert
            .That(GetTexts((await ListOwnCommentsAsync(a, pie)).Single().Comments))
            .IsEquivalentTo(["Lovely."]);
    }

    [Test]
    public async Task Four_A_commenter_cannot_change_the_cookbook_or_its_recipes()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);

        var edit = await App.Send<Result<Recipe>>(
            new UpdateSharedRecipe(b, cookbook.Id, pie.Id, pie.Version, "Changed", [], [])
        );
        var order = await App.Send<Result>(new SetSharedCookbookOrder(b, cookbook.Id, [pie.Id]));
        var takeOut = await App.Send<Result>(
            new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, pie.Id)
        );

        await Assert.That(edit.HasError<CookbookReadOnly>()).IsTrue();
        await Assert.That(order.HasError<CookbookReadOnly>()).IsTrue();
        await Assert.That(takeOut.HasError<CookbookReadOnly>()).IsTrue();
        await Assert
            .That((await App.OpenCookbookAsync(a, cookbook)).Recipes.Single().Title)
            .IsEqualTo("Pie");
    }

    [Test]
    public async Task Five_A_recipe_in_two_cookbooks_has_comments_for_each_and_two_readers_never_read_each_other()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var (first, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter, "Weeknights");
        var second = await App.MakeCookbook(a, "Holidays");
        await App.Add(a, second, pie);
        await App.AcceptAsync(c, await App.LinkAsync(a, second, CookbookShareRole.Commenter));

        await CommentOnSharedRecipeAsync(b, first, pie, "From B.");
        await CommentOnSharedRecipeAsync(c, second, pie, "From C.");

        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, first, pie)))
            .IsEquivalentTo(["From B."]);
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(c, second, pie)))
            .IsEquivalentTo(["From C."]);
        var parts = await ListOwnCommentsAsync(a, pie);
        await Assert
            .That(parts.Select(p => (p.CookbookName, GetTexts(p.Comments).Single())))
            .IsEquivalentTo(
                [("Holidays", "From C."), ("Weeknights", "From B.")],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Six_A_household_without_the_cookbook_or_the_recipe_in_it_is_told_there_is_no_such_thing_whatever_it_does()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Editor);
        var outside = await App.MakeRecipe(a, "Soup");
        var written = (await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.")).Value.Comment;

        var reads = await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
            new ListSharedRecipeComments(c, cookbook.Id, pie.Id)
        );
        var writes = await CommentOnSharedRecipeAsync(c, cookbook, pie, "Hello.");
        var deletes = await App.Send<Result>(
            new DeleteSharedRecipeComment(c, cookbook.Id, pie.Id, written.Id)
        );
        var readsOutside = await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
            new ListSharedRecipeComments(b, cookbook.Id, outside.Id)
        );
        var writesOutside = await CommentOnSharedRecipeAsync(b, cookbook, outside, "Hello.");
        var deletesOutside = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, outside.Id, written.Id)
        );
        var ownWritesOutside = await CommentOnOwnRecipeAsync(a, cookbook, outside, "Hello.");
        var ownWritesElsewhere = await CommentOnOwnRecipeAsync(c, cookbook, pie, "Hello.");

        await Assert.That(reads.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(writes.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(deletes.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(readsOutside.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(writesOutside.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(deletesOutside.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(ownWritesOutside.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(ownWritesElsewhere.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["Mine."]);
    }

    [Test]
    public async Task Seven_The_writer_and_the_household_that_has_the_cookbook_delete_a_comment_for_everyone_and_nobody_else_does()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        var aColleague = new Caller(Guid.NewGuid(), a.HouseholdId);
        var bColleague = new Caller(Guid.NewGuid(), b.HouseholdId);
        var mine = (await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.")).Value.Comment;
        var theirs = (await CommentOnOwnRecipeAsync(a, cookbook, pie, "Theirs.")).Value.Comment;

        var strangerOfB = await App.Send<Result>(
            new DeleteSharedRecipeComment(bColleague, cookbook.Id, pie.Id, mine.Id)
        );
        var bOnA = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, pie.Id, theirs.Id)
        );
        var byWriter = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, pie.Id, mine.Id)
        );
        var byMember = await App.Send<Result>(
            new DeleteRecipeComment(aColleague, cookbook.Id, pie.Id, theirs.Id)
        );

        await Assert.That(strangerOfB.HasError<CommentNotYours>()).IsTrue();
        await Assert.That(bOnA.HasError<CommentNotYours>()).IsTrue();
        await Assert.That(byWriter.IsSuccess).IsTrue();
        await Assert.That(byMember.IsSuccess).IsTrue();
        await Assert.That(await ListSharedCommentsAsync(b, cookbook, pie)).IsEmpty();
        await Assert.That((await ListOwnCommentsAsync(a, pie)).Single().Comments).IsEmpty();
    }

    [Test]
    public async Task A_writer_still_deletes_what_they_wrote_after_their_household_may_only_read()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        var mine = (await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.")).Value.Comment;
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;
        await App.Send<Result>(
            new SetCookbookShareRole(a, cookbook.Id, shareId, CookbookShareRole.Viewer)
        );

        var deleted = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, pie.Id, mine.Id)
        );

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await ListSharedCommentsAsync(b, cookbook, pie)).IsEmpty();
    }

    [Test]
    public async Task Nine_Taking_a_recipe_out_hides_its_comments_and_putting_it_back_shows_them_again()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Editor);
        await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.");

        await App.Send<Result>(new TakeRecipeOutOfSharedCookbook(b, cookbook.Id, pie.Id));
        var hidden = await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
            new ListSharedRecipeComments(b, cookbook.Id, pie.Id)
        );
        var hiddenOwn = await ListOwnCommentsAsync(a, pie);
        await App.Add(a, cookbook, pie);

        await Assert.That(hidden.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(hiddenOwn).IsEmpty();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["Mine."]);
        await Assert
            .That(GetTexts((await ListOwnCommentsAsync(a, pie)).Single().Comments))
            .IsEquivalentTo(["Mine."]);
    }

    [Test]
    public async Task Ten_A_household_whose_share_ended_no_longer_reads_and_what_it_wrote_stays()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.");
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;
        await App.Send<Result>(new EndCookbookShare(a, cookbook.Id, shareId));

        var read = await App.Send<Result<IReadOnlyList<RecipeCommentView>>>(
            new ListSharedRecipeComments(b, cookbook.Id, pie.Id)
        );

        await Assert.That(read.HasError<NoSuchCookbook>()).IsTrue();
        await Assert
            .That(GetTexts((await ListOwnCommentsAsync(a, pie)).Single().Comments))
            .IsEquivalentTo(["Mine."]);
    }

    [Test]
    public async Task Eleven_The_role_the_household_that_has_the_cookbook_picks_counts_from_the_next_request()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Viewer);
        var shareId = (await App.ListSharesAsync(a, cookbook)).Single().Id;
        async Task Pick(CookbookShareRole role) =>
            await App.Send<Result>(new SetCookbookShareRole(a, cookbook.Id, shareId, role));

        var asViewer = await CommentOnSharedRecipeAsync(b, cookbook, pie, "One.");
        await Pick(CookbookShareRole.Commenter);
        var asCommenter = await CommentOnSharedRecipeAsync(b, cookbook, pie, "Two.");
        await Pick(CookbookShareRole.Editor);
        var asEditor = await CommentOnSharedRecipeAsync(b, cookbook, pie, "Three.");
        await Pick(CookbookShareRole.Viewer);
        var backToViewer = await CommentOnSharedRecipeAsync(b, cookbook, pie, "Four.");

        await Assert.That(asViewer.HasError<CommentsNotAllowed>()).IsTrue();
        await Assert.That(asCommenter.IsSuccess).IsTrue();
        await Assert.That(asEditor.IsSuccess).IsTrue();
        await Assert.That(backToViewer.HasError<CommentsNotAllowed>()).IsTrue();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["Two.", "Three."], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_blank_comment_is_refused_and_saves_nothing()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);

        var refused = await CommentOnSharedRecipeAsync(b, cookbook, pie, "  \r\n ");

        await Assert
            .That(refused.Errors.OfType<RecipeCommentInvalid>().Single().Problem)
            .IsEqualTo(RecipeCommentProblem.Blank);
        await Assert.That(await ListSharedCommentsAsync(b, cookbook, pie)).IsEmpty();
    }

    [Test]
    public async Task A_cookbook_has_a_part_on_the_recipe_page_only_when_a_household_has_it_or_it_has_comments()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var pie = await App.MakeRecipe(a, "Pie");
        var alone = await App.MakeCookbook(a, "Alone");
        var waiting = await App.MakeCookbook(a, "Waiting");
        var shared = await App.MakeCookbook(a, "Shared");
        var talked = await App.MakeCookbook(a, "Talked about");
        foreach (var book in new[] { alone, waiting, shared, talked })
            await App.Add(a, book, pie);
        await App.LinkAsync(a, waiting, CookbookShareRole.Viewer);
        await App.AcceptAsync(b, await App.LinkAsync(a, shared, CookbookShareRole.Viewer));
        await CommentOnOwnRecipeAsync(a, talked, pie, "Only us.");

        var parts = await ListOwnCommentsAsync(a, pie);

        await Assert
            .That(parts.Select(p => (p.CookbookName, p.Comments.Count)))
            .IsEquivalentTo([("Shared", 0), ("Talked about", 1)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Deleting_the_recipe_or_the_cookbook_deletes_the_comments_with_it()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        var soup = await App.MakeRecipe(a, "Soup");
        await App.Add(a, cookbook, soup);
        await CommentOnSharedRecipeAsync(b, cookbook, pie, "On the pie.");
        await CommentOnSharedRecipeAsync(b, cookbook, soup, "On the soup.");

        await App.Send<Result>(new DeleteRecipe(a, pie.Id));
        var afterRecipe = await App.UsePortAsync<
            IRecipeCommentRepository,
            IReadOnlyList<RecipeComment>
        >(c => c.ListForRecipeAsync(a.HouseholdId, pie.Id));
        await App.Send<Result>(new DeleteCookbook(a, cookbook.Id));
        var afterCookbook = await App.UsePortAsync<
            IRecipeCommentRepository,
            IReadOnlyList<RecipeComment>
        >(c => c.ListForRecipeAsync(a.HouseholdId, soup.Id));

        await Assert.That(afterRecipe).IsEmpty();
        await Assert.That(afterCookbook).IsEmpty();
    }

    [Test]
    public async Task A_comment_id_of_another_household_deletes_nothing_and_is_not_found()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (d, e) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        var (other, tart) = await ShareAsync(d, e, CookbookShareRole.Commenter);
        var written = (await CommentOnSharedRecipeAsync(b, cookbook, pie, "Mine.")).Value.Comment;

        var bySharedReader = await App.Send<Result>(
            new DeleteSharedRecipeComment(e, other.Id, tart.Id, written.Id)
        );
        var byOwner = await App.Send<Result>(
            new DeleteRecipeComment(d, other.Id, tart.Id, written.Id)
        );
        var elsewhereInTheCookbook = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, pie.Id, Guid.NewGuid())
        );

        await Assert.That(bySharedReader.HasError<NoSuchRecipeComment>()).IsTrue();
        await Assert.That(byOwner.HasError<NoSuchRecipeComment>()).IsTrue();
        await Assert.That(elsewhereInTheCookbook.HasError<NoSuchRecipeComment>()).IsTrue();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["Mine."]);
    }

    [Test]
    public async Task A_comment_is_kept_with_the_cookbook_and_recipe_it_was_made_on()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareAsync(a, b, CookbookShareRole.Commenter);
        var soup = await App.MakeRecipe(a, "Soup");
        await App.Add(a, cookbook, soup);
        var written = (await CommentOnSharedRecipeAsync(b, cookbook, pie, "On the pie."))
            .Value
            .Comment;

        var onSoup = await App.Send<Result>(
            new DeleteSharedRecipeComment(b, cookbook.Id, soup.Id, written.Id)
        );

        await Assert.That(onSoup.HasError<NoSuchRecipeComment>()).IsTrue();
        await Assert.That(await ListSharedCommentsAsync(b, cookbook, soup)).IsEmpty();
        await Assert
            .That(GetTexts(await ListSharedCommentsAsync(b, cookbook, pie)))
            .IsEquivalentTo(["On the pie."]);
    }
}
