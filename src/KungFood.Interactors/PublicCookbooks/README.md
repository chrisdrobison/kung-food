# Public cookbooks

A cookbook has one public link, `/c/<token>`, that anyone reads with no account. Decision: [ADR 0097](../../../doc/decisions/0097-a-public-page-for-a-cookbook.md), and for its look [ADR 0189](../../../doc/decisions/0189-the-public-page-in-the-apps-look.md).

## Rules

1. The token is made by `PublicCookbookRules.GenerateToken` and stored as it is (`PublicCookbookLinks`), so the owner's dialog can show it again. Turning on answers the link the cookbook has; turning off deletes it. An owner message on a cookbook the household does not have is `NoSuchCookbook`, also when it is shared with it.
2. A public message (`ReadPublicCookbook`, `ReadPublicRecipe`, `ReadPublicRecipePhotoImage`) carries no `Caller`: the token is the only credential. `PublicCookbookRules.IsToken` refuses a token not shaped like ours before any read, and `FindByTokenAsync` is the one lookup that ignores the household filter. Every later read uses the existing ports with the household it returned.
3. Every way of not being there is `NoSuchPublicPage`: no such token, a cookbook deleted, a recipe not in the cookbook now, a photo that is not ready or has no such variant.
4. What is shown of a recipe is `SharedRecipe` (Domain) and nothing else, with its photo only when ready. No food warning is worked out: nothing about eaters is read.
5. Shared work with other slices is an internal service, never a call to their handler: `CookbookRecipes`, `RecipePhotoImages`, `RecipeJsonLd` (the writer of the export, with its `kungFood` extension left out).
6. A read never changes anything.
7. The cookbook's picture comes from `CookbookCovers.PickCover`, the shelf's rule, over the recipes already listed: `CoverRecipeId` is a recipe of the page, which has a photo only if that one is ready.

## Where things are

`PublicCookbookLinksController` (the household that has the cookbook) and `PublicCookbookPagesController` with `PublicPages/` (the HTML). Web app: `features/cookbookSharing/PublicPageSection.vue`.
