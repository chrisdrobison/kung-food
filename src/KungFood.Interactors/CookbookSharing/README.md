# Cookbook sharing

A household lets another household read one of its cookbooks, by a link that works once. Decision: [ADR 0094](../../../doc/decisions/0094-sharing-a-cookbook-with-a-household.md).

## Rules

1. A link's token is made and kept as an invitation's is (`UrlSafeToken`, only the SHA-256 stored). The token is in the answer to `CreateCookbookShare` once.
2. Every refusal of a token is `CookbookShareNotUsable`, whatever the cause. A household that has the cookbook gets `CookbookAlreadyYours`; one that already reads it gets it again as a success. Neither spends the link.
3. Every read of the other household's data finds the share by the caller's household and the cookbook id, then uses the existing ports with the owner's household id. The recipe must be in the cookbook's `RecipeIds` before it, or its photo, is read. No `Caller` is made for the other household.
4. What the reader sees of a recipe is `SharedRecipe` (Domain) and nothing else; food warnings use the reader's eaters (`EaterRoster` of the caller's household).
5. Shared work with other slices is an internal service here, never a call to their handler: `CookbookRecipes`, `RecipeReading`, `RecipePhotoImages`.
6. Nothing a reader asks changes the cookbook or its recipes. Online only.

## Where things are

`CookbookSharesController` (the household that has the cookbook) and `SharedCookbooksController` (the household that reads). Web app: `features/cookbookSharing/`.
