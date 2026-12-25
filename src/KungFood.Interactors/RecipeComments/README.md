# Recipe comments

What households that have a shared cookbook say about its recipes. Decisions: [ADR 0098](../../../doc/decisions/0098-comments-on-a-shared-recipe.md), [ADR 0188](../../../doc/decisions/0188-a-shared-cookbook-in-the-apps-look.md).

## Rules

1. A comment belongs to a recipe in one cookbook and is kept in the household that has the cookbook. Every read and write names that household's id; for the household that reads, `SharedCookbookAccess.FindSharedCookbookAsync` finds it first, and `IRecipeCommentRepository` never ignores the household filter.
2. A write checks, in this order, the share or cookbook, the recipe in it, the role (`Commenter` or `Editor` for a reader, any member for the household that has the cookbook), and last the text (`RecipeCommentRules`). A household with no right is told `NoSuchCookbook` or `NoSuchRecipe` and nothing more.
3. Who may delete is `RecipeCommentRules.MayDelete`: the writer's account, or a member of the household that has the cookbook. A comment id that is not this recipe's in this cookbook is `NoSuchRecipeComment`.
4. No foreign key joins a comment to the recipe's place in the cookbook, so taking the recipe out only hides its comments. Cascades from the cookbook and the recipe delete them.
5. Names are read from `IAccountRepository` and `IHouseholdRepository` each time a comment is listed (`CommentViews`) and are null when gone; `CanDelete` is worked out here for the caller, never in the client.
6. Comments are not part of `SharedRecipe`, the public page, a saved copy or the export. Online only, nothing kept on the device.

## Where things are

`SharedRecipeCommentsController` (the household that reads) and `RecipeCommentsController` (the household that has the cookbook). Web app: `features/recipeComments/`; `useCommentThread` holds one recipe's comments for both the page's thread and the shared recipe's side panel.
