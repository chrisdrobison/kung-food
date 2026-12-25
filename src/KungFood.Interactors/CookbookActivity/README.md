# Cookbook activity

What happened in a cookbook that another household has or reads, and what is new for a person. Decisions: [ADR 0099](../../../doc/decisions/0099-activity-of-a-shared-cookbook.md), [ADR 0188](../../../doc/decisions/0188-a-shared-cookbook-in-the-apps-look.md).

## Rules

1. There is no log. The entries are read by `ICookbookActivityRepository` from what is kept: a recipe's place in the cookbook (`AddedAt`, `AddedBy`), a recipe's saved versions (after the first, not `TagsOnly`, after the recipe was added; `SavedByHouseholdId` says who saved it when it is not the household that has the recipe) and the cookbook's comments on recipes that are in it now. `Snapshot` is never loaded.
2. `CookbookActivityRules` (Domain) is the pure part: `Entries` orders newest first, joins the saves of one recipe by one person from one household that follow each other, and keeps 50; `IsNew` says whether an entry is new for a reader. Handlers do not repeat them.
3. Every handler finds the cookbook the same way: the caller's own first, then the share (`ICookbookShareRepository.FindAccessAsync`, which gives the household that has it and when it accepted), else `NoSuchCookbook`. A reader's list starts at the time it accepted; the owner's has no start. Every read names the household that has the cookbook.
4. What a person has seen is `CookbookActivityReads`, in the household of the person. `MarkCookbookActivitySeen` keeps the earlier of the time sent and now, and the adapter never moves a mark back.
5. `CountNewCookbookActivity` counts over the same 50 entries `GetCookbookActivity` lists, for the household's own cookbooks that another household has accepted (`ListAcceptedCookbookIdsAsync`) and every cookbook it reads, zero included.
6. Names are read each time (`DisplayNameLookup`, shared with `RecipeComments`) and are null when gone. Online only, nothing kept on the device.
7. Anything that saves a recipe says who saved it with `RecipeSavedBy`; only `RenameTag` sets `TagsOnly`.
8. The entries with whether each is new are read by `CookbookActivityReading`, which `CookbookSharing` uses too for New on a shared cookbook's cards.

## Where things are

`CookbookActivityController`. Web app: `features/cookbookActivity/` (the store, the What's new button and its panel), with the count on `CookbookTile`, `AppNavItem` and the phone's recipe list.
