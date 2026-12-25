# 0099: Activity of a shared cookbook: read from what is already kept, and what is new is counted per person

Date: 2026-12-17. Status: accepted.

## Context

Issue 374, the sixth slice of epic 27, on top of [ADR 0094](0094-sharing-a-cookbook-with-a-household.md), [ADR 0095](0095-editing-a-shared-cookbook.md) and [ADR 0098](0098-comments-on-a-shared-recipe.md). Households that share a cookbook want to see what the other did in it, and to be told when something is new, without a second record of what is already kept.

## Decision

1. **Three kinds of entry, read from what is kept.** A recipe was *added*: the recipe's place in the cookbook now keeps `AddedAt` and `AddedBy`. A recipe was *changed*: a saved version after the first, saved after the recipe was added. A recipe was *commented on*: a comment of this cookbook on a recipe that is in it now. A deleted comment, or a recipe taken out, is gone from the activity because what it was read from is gone.
2. **Two small additions to what is kept.** `CookbookRecipes.AddedAt` and `AddedBy` (null for what was there before, and for a recipe an archive restore puts back, so a restore makes no "added" entry). `RecipeVersions.SavedByHouseholdId` (null: the household that has the recipe, so a save by an editor of another household says which) and `TagsOnly` (true for the save a tag rename makes, which is not a change). A reorder keeps both columns.
3. **What a change is.** A version after the first, not tags-only, saved after `AddedAt` when there is one. Saves of one recipe by one person from one household that follow each other in the list, with no other entry between, are one entry at the latest time.
4. **How much.** The newest 50 entries, newest first, no paging. The adapter reads the newest 200 of each kind and never the snapshot; the rule joins and cuts to 50.
5. **Who sees what.** Any member of the household that has the cookbook sees all of it. A household that reads it, in any role, sees what happened at or after it accepted the share (`AcceptedAt` of the share). A household with no share, or whose share ended, gets `no-such-cookbook`, as everywhere in 0094.
6. **What is new** is decided for one person: another household did it, after the person's mark of what they have seen, and not before the household accepted the share. Without a mark or an acceptance there is no limit on that side. A household's own entries are listed and never new. The mark is `CookbookActivityReads`, one row for each person and cookbook, in the household of the person, with the household that has the cookbook as a foreign key to the cookbook, so it goes with the person, the household or the cookbook. It is set to the earlier of the time sent and now, by one statement that never moves it back, so two at once do not fail.
7. **Counts.** One item for each cookbook that has activity to show: the household's own cookbooks that another household has accepted, and every cookbook it reads, each with its new entries counted over the same 50 it lists. A count of zero is listed. A cookbook nobody else has is not counted and has no button.
8. **Where it shows.** An Activity button on the page of such a cookbook, with the new count beside it, opens a sheet; when the entries have loaded the person's mark is set through the newest entry and the count in the app becomes zero, while the entries keep their New word until the sheet closes. The tile of the cookbook says how many are new, the total is on Cookbooks in the side bar and on Recipes in the phone's bottom bar, and on a phone the recipe list has one line to the cookbooks. The app reads the counts when it starts, when it comes back online, when the page is shown again and when the person opens the cookbooks. A failed read keeps what the app had. Nothing is kept on the device.
9. **Names are read when shown,** as in 0098: from the account and the household, left out when gone.

## Costs accepted

1. A recipe put in a cookbook before this has no "added" entry, and a save made before it was added cannot be told from one made after it when `AddedAt` is empty, so the saves of such a recipe all count.
2. A save by another household before this has no household of its own, so it counts as the household that has the recipe.
3. A save by an editor or the owner that only changed tags, or nothing visible, still shows as a change.
4. A household that reads now sees the names of the people in the household that has the cookbook, and of other households that edit it, as 0098 already showed for comments.
5. The counts make a few reads for each shared cookbook each time the app opens, the page is shown again or the cookbooks are opened.
6. Nobody is told while the app is closed.

## Not built

Cooked and rated entries (a reader is not given the cook log), an entry for a recipe taken out, a new order, a renamed cookbook, a share made, accepted or ended, push, email or live updates, paging or filters, turning notices off, a link straight to the comment, and activity on the public page, in the export, offline or over MCP.

## Not chosen

1. **A separate event log written beside each change.** Two records of one fact, and deletions to chase: a deleted comment or a recipe taken out would have to remove its entries too.
2. **A feed for the whole household.** The activity of a cookbook is what two households that share it have in common; a feed of everything would be a different feature.
3. **Marking seen when the sheet opens, before the entries are read.** The mark could pass entries the person never saw.

Added later: the button and panel are called What's new, an entry about a comment on a shared recipe opens its comments, and a card says New for a recipe added, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).
