using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.RecipeComments;
using KungFood.Interactors.CookbookSharing;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.RecipeComments;

[WolverineHandler]
public static class RecipeCommentsHandlers
{
    public static async Task<Result<IReadOnlyList<RecipeCommentView>>> Handle(
        ListSharedRecipeComments query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeCommentRepository comments,
        IAccountRepository accounts,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var readable = await SharedCookbookAccess.FindSharedCookbookAsync(
            query.Caller,
            query.CookbookId,
            query.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult<IReadOnlyList<RecipeCommentView>>();

        return Result.Ok(
            await CommentViews.ReadAsync(
                await comments.ListAsync(
                    readable.Value.OwnerHouseholdId,
                    query.CookbookId,
                    query.RecipeId,
                    cancellationToken
                ),
                query.Caller.AccountId,
                false,
                accounts,
                households,
                cancellationToken
            )
        );
    }

    public static async Task<Result<RecipeCommentView>> Handle(
        CommentOnSharedRecipe command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeCommentRepository comments,
        IAccountRepository accounts,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var readable = await SharedCookbookAccess.FindSharedCookbookAsync(
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult<RecipeCommentView>();
        if (readable.Value.Role == CookbookShareRole.Viewer)
            return Result.Fail<RecipeCommentView>(new CommentsNotAllowed());

        return await AddCommentAsync(
            readable.Value.OwnerHouseholdId,
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            command.Text,
            false,
            comments,
            accounts,
            households,
            clock,
            cancellationToken
        );
    }

    public static async Task<Result> Handle(
        DeleteSharedRecipeComment command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeCommentRepository comments,
        CancellationToken cancellationToken
    )
    {
        var readable = await SharedCookbookAccess.FindSharedCookbookAsync(
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (readable.IsFailed)
            return readable.ToResult();

        return await RemoveCommentAsync(
            readable.Value.OwnerHouseholdId,
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            command.CommentId,
            false,
            comments,
            cancellationToken
        );
    }

    public static async Task<Result<IReadOnlyList<RecipeConversation>>> Handle(
        ListRecipeComments query,
        IRecipeRepository recipes,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        IRecipeCommentRepository comments,
        IAccountRepository accounts,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<IReadOnlyList<RecipeConversation>>(new NoSuchRecipe());

        var views = await CommentViews.ReadAsync(
            await comments.ListForRecipeAsync(householdId, query.RecipeId, cancellationToken),
            query.Caller.AccountId,
            true,
            accounts,
            households,
            cancellationToken
        );
        var conversations = new List<RecipeConversation>();
        foreach (
            var cookbook in await cookbooks.ListForRecipeAsync(
                householdId,
                query.RecipeId,
                cancellationToken
            )
        )
        {
            var written = views.Where(v => v.Comment.CookbookId == cookbook.Id).ToList();
            if (
                written.Count > 0
                || (
                    await shares.ListAsync(
                        householdId,
                        cookbook.Id,
                        clock.GetUtcNow(),
                        cancellationToken
                    )
                ).Any(s => s.SharedWithHouseholdId is not null)
            )
                conversations.Add(new RecipeConversation(cookbook.Id, cookbook.Name, written));
        }

        return Result.Ok<IReadOnlyList<RecipeConversation>>(conversations);
    }

    public static async Task<Result<RecipeCommentView>> Handle(
        CommentOnRecipe command,
        ICookbookRepository cookbooks,
        IRecipeCommentRepository comments,
        IAccountRepository accounts,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var held = await CheckRecipeInCookbookAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            cancellationToken
        );
        if (held.IsFailed)
            return held.ToResult<RecipeCommentView>();

        return await AddCommentAsync(
            command.Caller.HouseholdId,
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            command.Text,
            true,
            comments,
            accounts,
            households,
            clock,
            cancellationToken
        );
    }

    public static async Task<Result> Handle(
        DeleteRecipeComment command,
        ICookbookRepository cookbooks,
        IRecipeCommentRepository comments,
        CancellationToken cancellationToken
    )
    {
        var held = await CheckRecipeInCookbookAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            command.RecipeId,
            cookbooks,
            cancellationToken
        );
        if (held.IsFailed)
            return held;

        return await RemoveCommentAsync(
            command.Caller.HouseholdId,
            command.Caller,
            command.CookbookId,
            command.RecipeId,
            command.CommentId,
            true,
            comments,
            cancellationToken
        );
    }

    private static async Task<Result> CheckRecipeInCookbookAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        ICookbookRepository cookbooks,
        CancellationToken cancellationToken
    )
    {
        if (
            await cookbooks.FindAsync(householdId, cookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        return cookbook.RecipeIds.Contains(recipeId)
            ? Result.Ok()
            : Result.Fail(new NoSuchRecipe());
    }

    private static async Task<Result<RecipeCommentView>> AddCommentAsync(
        Guid ownerHouseholdId,
        Caller caller,
        Guid cookbookId,
        Guid recipeId,
        string? typed,
        bool callerHasCookbook,
        IRecipeCommentRepository comments,
        IAccountRepository accounts,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var text = RecipeCommentRules.CleanText(typed);
        if (RecipeCommentRules.FindTextProblem(text) is { } problem)
            return Result.Fail<RecipeCommentView>(new RecipeCommentInvalid(problem));

        var comment = new RecipeComment(
            Guid.CreateVersion7(),
            cookbookId,
            recipeId,
            text,
            caller.AccountId,
            caller.HouseholdId,
            clock.GetUtcNow()
        );
        await comments.AddAsync(ownerHouseholdId, comment, cancellationToken);
        return Result.Ok(
            (
                await CommentViews.ReadAsync(
                    [comment],
                    caller.AccountId,
                    callerHasCookbook,
                    accounts,
                    households,
                    cancellationToken
                )
            ).Single()
        );
    }

    private static async Task<Result> RemoveCommentAsync(
        Guid ownerHouseholdId,
        Caller caller,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        bool callerHasCookbook,
        IRecipeCommentRepository comments,
        CancellationToken cancellationToken
    )
    {
        if (
            await comments.FindAsync(
                ownerHouseholdId,
                cookbookId,
                recipeId,
                commentId,
                cancellationToken
            )
            is not { } found
        )
            return Result.Fail(new NoSuchRecipeComment());
        if (!RecipeCommentRules.MayDelete(found, caller.AccountId, callerHasCookbook))
            return Result.Fail(new CommentNotYours());

        return await comments.RemoveAsync(
            ownerHouseholdId,
            cookbookId,
            recipeId,
            commentId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchRecipeComment());
    }
}
