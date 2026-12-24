# Cookbook sharing

A household lets another household read, comment on, or edit, one of its cookbooks, by a link that works once. Decisions: [ADR 0094](../../../doc/decisions/0094-sharing-a-cookbook-with-a-household.md), [ADR 0095](../../../doc/decisions/0095-editing-a-shared-cookbook.md), [ADR 0096](../../../doc/decisions/0096-saving-a-copy-of-a-shared-recipe.md), [ADR 0098](../../../doc/decisions/0098-comments-on-a-shared-recipe.md).

## Rules

1. A link's token is made and kept as an invitation's is (`UrlSafeToken`, only the SHA-256 stored). The token is in the answer to `CreateCookbookShare` once.
2. Every refusal of a token is `CookbookShareNotUsable`, whatever the cause. A household that has the cookbook gets `CookbookAlreadyYours`; one that already reads it gets it again as a success. Neither spends the link.
3. Every read of the other household's data finds the share by the caller's household and the cookbook id, then uses the existing ports with the owner's household id. The recipe must be in the cookbook's `RecipeIds` before it, or its photo, is read. No `Caller` is made for the other household.
4. What the reader sees of a recipe is `SharedRecipe` (Domain) and nothing else; food warnings use the reader's eaters (`EaterRoster` of the caller's household). Of a cookbook's list the reader also sees its colour and its cover (recipe, title, photo), by the owner's rule (`CookbookCoverReading`).
5. Shared work with other slices is an internal service here, never a call to their handler: `CookbookRecipes`, `RecipeReading`, `RecipePhotoImages`, `RecipeSaving`.
6. A read never changes anything. A write (`UpdateSharedRecipe`, `TakeRecipeOutOfSharedCookbook`, `SetSharedCookbookOrder`) goes through `FindEditableCookbookAsync`: the share, then the cookbook, then the recipe in it, then the role, so a household with no right is told `NoSuchCookbook` or `NoSuchRecipe` and a viewer `CookbookReadOnly`. A recipe is saved by `RecipeSaving` with the owner's household id and a `RecipeSavedBy` that names the editor's account and the editor's household, so the version says who saved it from where, and keeps its tags whatever the request carries. Online only.
7. Only a member of the household that has the cookbook sets a share's role (`SetCookbookShareRole`); a link's role is the share's once it is taken, and a household that already has the cookbook keeps its own.
8. `SaveCopyOfSharedRecipe` is a read of the other household and a write of the caller's own. It finds the share, the cookbook and the recipe in it as every read does (`SharedCookbookAccess.FindSharedCookbookAsync`), makes the copy with `RecipeCopier.CopyRecipe`, and adds it with the caller's household id and account id; a viewer may. The copy's photo is made only from a ready photo's largest WebP variant, read with the owner's household id and stored in the caller's household before the recipe is added; `photo.Original` is never read. If adding the recipe or recording the photo throws, the stored blob is removed. `SharedRecipe.HidePrivateParts` gives no `CopiedFrom`, so a copy of a copy names only the household it was copied from.
9. A share's role is `Viewer`, `Commenter` or `Editor`; only `Editor` passes `FindEditableCookbookAsync`. `SharedCookbookAccess.FindSharedCookbookAsync` (share, cookbook, recipe in it) is the one access check, used here and by `RecipeComments`; neither calls the other's handler.

## Where things are

`CookbookSharesController` (the household that has the cookbook) and `SharedCookbooksController` (the household that reads). Web app: `features/cookbookSharing/`.
