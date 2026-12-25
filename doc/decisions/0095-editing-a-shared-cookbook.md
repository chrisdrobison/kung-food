# 0095: Editing a shared cookbook: a share has a role, and a household that may edit changes the one recipe the other household has

Date: 2026-12-16. Status: accepted.

## Context

Issue 366, the second slice of epic 27, on top of [ADR 0094](0094-sharing-a-cookbook-with-a-household.md). A household that shares a cookbook may want the other household to change it, not only read it. There is one recipe, in the household that has it, with the history of [ADR 0017](0017-recipe-versions-as-snapshots.md); a copy would go stale and needs the save-a-copy slice's attribution rules.

## Decision

1. **A role on the share.** `Viewer` or `Editor`, for every member of the reading household. It is a column of `CookbookShares` (the string of the enum); shares made before this slice are `Viewer` by the column's default. The link carries it from the moment it is made, and the share keeps it when the link is taken. Any member of the household that has the cookbook chooses it, and changes it later with `PUT .../shares/{shareId}` without a new link.
2. **A household that already has the cookbook** keeps the role it has when it opens another link, whatever that link's role, and the link is not used up. A link never upgrades.
3. **What an editor changes.** A recipe in the cookbook by the rules of its own household's save (the same version check, `recipe-changed`, and the same field refusals); the order of the recipes; taking a recipe out of the cookbook. The recipe stays in its household and an editor cannot put it back. An editor cannot delete a recipe, change its photo or tags or read its history, and cannot rename, delete or share the cookbook or see who else has it.
4. **The order of checks.** The share is found by the caller's household, then the cookbook, then, for a recipe save, the recipe in the cookbook, and only then the role. A household with no right to a cookbook or recipe gets `no-such-cookbook` or `no-such-recipe`; a viewer gets `cookbook-read-only` (403). Taking out a recipe that is not in the cookbook is a success, as in the household's own cookbook, but a viewer is refused whether or not it is there. One private helper in the handlers does this.
5. **The save is the recipe's next version, by the person who made it.** `RecipeSaving` (Interactors/Recipes) is the body of `UpdateRecipe`, which both handlers use; it takes the owner's household id and the saving account's id, so no `Caller` is made for the other household and no handler calls another slice's handler. `RecipeVersions.SavedBy` has no foreign key, so an account of another household can be the saver, and the owner's history names that person.
6. **Tags are kept, whatever the request says.** The reader is never shown tags, so an editor's request carries none; the shared save ignores the tags in a request, never refuses over them and keeps the recipe's. Provenance is kept as in the household's own save; the photo and the cook log are stored apart and are not touched.
7. **The answer** to the save is the recipe as `GetSharedRecipe` shows it (`SharedRecipe.Of`, food warnings for the eaters of the editing household, the photo).
8. **The web app.** The share dialog has a choice, Read or Edit; a household's row says what it can do and has a menu; the shared cookbook of an editor has Change order and Remove from cookbook (after a question); the shared recipe has Edit, which opens the recipe editor without the photo and tags. The editor, its save and the ordering list are the household's own, given a target and a set of calls. Opening the edit address as a viewer shows the read-only sentence. Online only, nothing kept on the device.

## Costs accepted

1. The household that has the recipe sees the name of the person who saved a version, in its history.
2. An edit changes the recipe everywhere the household uses it: its cookbooks, its plan, its shopping list.
3. The role is checked at the start of a request, so a change already running when the role is taken away still lands.
4. An editor cannot see the recipe's tags, so cannot know the save leaves them be.

## Not built

Adding a recipe to a shared cookbook (it needs the rules for a recipe that moves between households), changing the photo or tags, the name and description, a commenter role, comments, an activity feed, public links, telling anyone that a recipe changed, live updates, and the MCP tools.

## Not chosen

1. **A role per person.** The household is the unit, as in 0094.
2. **A link that upgrades a household that already reads.** A link would then change what a household may do without a member of the household that has the cookbook choosing it; the choice is the role change.
3. **Edits kept as suggestions** that the household that has the recipe accepts: that is the suggestions workflow of epic 34.
4. **Refusing tags in the request.** The editor cannot see them, so a client that sends none, or its own, must not be refused or wipe them.

Added later: a third role, `Commenter`, and comments on the recipes, see [0098](0098-comments-on-a-shared-recipe.md).

Added later: a save by an editor keeps the household that made it, and the activity shows it, see [0099](0099-activity-of-a-shared-cookbook.md).

Added later: an editor also moves recipes between a cookbook's sections and changes the order of its sections, see [0101](0101-sections-in-a-cookbook.md).

Added later: an editor changes a recipe's place, or takes it out, from its panel, and the recipe's Edit is in its menu, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).
