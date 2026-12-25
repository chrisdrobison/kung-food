# 0094: Sharing a cookbook with a household: a single-use link gives another household a read-only view of it

Date: 2026-12-16. Status: accepted.

## Context

Issue 364, the first slice of epic 27. Cookbooks ([ADR 0041](0041-cookbooks.md)) belong to one household. A household wants another household to read one, always as it is now, without copying it. Invitations ([ADR 0014](0014-invitations.md)) already give a link that works once, and households are kept apart by the context's filter ([ADR 0065](0065-household-scoping-without-row-level-security.md)).

## Decision

1. **A household, not a person.** A cookbook is shared with a household; every member of it can read. Any member of the household that has the cookbook may make a link, see who reads it and stop sharing.
2. **The link.** `/cookbooks/join#<token>`. The token is 32 random bytes as 43 URL-safe characters (`UrlSafeToken`, now shared by invitations, the calendar feed and shares), shown once, only its SHA-256 stored, one household, 7 days. The part after `#` is not sent to a server when the page opens.
3. **One table.** `CookbookShares` in the household that has the cookbook: the cookbook, the token hash, who made it and when, when it expires, and, once taken, the household that reads, who accepted and when. It cascades from the cookbook and from the reading household; `(CookbookId, SharedWithHouseholdId)` is unique. Ending a share deletes the row; deleting the cookbook ends every share of it.
4. **Accepting.** An unusable token (unknown, expired, used, withdrawn) is one refusal, `cookbook-share-not-usable` (404). The household that has the cookbook gets `cookbook-already-yours` (409). A household that already reads it gets it again and the link is not used. One link is taken by one household also when two accept at once (a conditional update on the row); two links of one cookbook taken by one household at once take turns on an advisory lock and give one share.
5. **Reading.** The reader's request finds the share by its own household and the cookbook id, then reads with the existing ports using the owner's household id, after checking the recipe is in the cookbook. No `Caller` is made for the other household and no table is kept on the reader's side. A cookbook that is not shared reads as `no-such-cookbook`, a recipe not in it as `no-such-recipe`.
6. **What is given.** The cookbook's name and description, the sharing household's name, its recipes in order; a recipe's title, photo, yield, times, ingredients, steps, notes and the web address it came from. Not given: the cook log and last cooked date, tags, versions, and how it came in. `SharedRecipe` (Domain) says so once. A recipe an assistant saved with an address comes out as a plain web source. Foods an eater does not eat are named for the eaters of the household that reads.
7. **The opt-outs.** Only `CookbookShareRepository` ignores the filter: accepting by token hash and finding, listing and leaving by the reading household's id, each comparing the column that names it; the rest works inside the owner's household (rule 5 of the Postgres README).
8. **Online only**, as cookbooks are. Nothing shared is kept on the device.

## Costs accepted

1. The token can land in the sign-in address, and so in an access log, when someone signs in with Google, because the return address travels as a query parameter. The link works once and ends in 7 days.
2. A photo already seen stays in that browser's cache for up to a year, as the household's own photos do, after the share ends.
3. A link does not say what it is for until it is accepted.
4. Any member may share, not only an owner. They can already delete the cookbook and export every recipe.
5. Reading a shared cookbook makes a few reads per cookbook (the share, the cookbook, the household name), not one joined query.

## Not built

An editor or commenter role, public links, saving a copy, comments, an activity feed, cooking, planning, shopping or pantry marks from a shared recipe, shared cookbooks in the side bar, search, MCP tools, the export, live updates, reading offline, choosing the household on the join page, and showing what a link is for before it is accepted.

## Not chosen

1. **Sharing with a person.** Households are the unit everything else belongs to, and a person can belong to several.
2. **A copy of the cookbook per household.** It would go stale and needs the save-a-copy slice's attribution rules.
3. **A second table on the reader's side.** One row has one home; the reader's list is a query by the column that names it.
4. **A `Caller` for the other household.** A `Caller` is proof of membership; reading someone else's cookbook is not membership.

Added later: a share has a role, so the other household can edit, see [0095](0095-editing-a-shared-cookbook.md).

Added later: a household can save a copy of a shared recipe, see [0096](0096-saving-a-copy-of-a-shared-recipe.md).

Added later: a cookbook can have a public page that needs no account, see [0097](0097-a-public-page-for-a-cookbook.md).

Added later: a share can let the other household comment on the recipes, see [0098](0098-comments-on-a-shared-recipe.md).

Added later: a shared cookbook has an activity of what others added, changed and commented on, see [0099](0099-activity-of-a-shared-cookbook.md).

Added later: the shared cookbook has the cookbook page's look with marks on its cards, joining asks which household, and the household that used a link can use it again, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).
