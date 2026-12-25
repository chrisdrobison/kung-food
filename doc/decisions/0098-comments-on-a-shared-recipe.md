# 0098: Comments on a shared recipe: a comment belongs to a recipe in one cookbook, and a third role may write it

Date: 2026-12-16. Status: accepted.

## Context

Issue 372, the fifth slice of epic 27, on top of [ADR 0094](0094-sharing-a-cookbook-with-a-household.md) and [ADR 0095](0095-editing-a-shared-cookbook.md). A household that shares a cookbook wants the other to say something about a recipe without being let change it. The same recipe may be in two cookbooks shared with households that know nothing of each other.

## Decision

1. **A third role, `Commenter`,** between `Viewer` and `Editor`, stored as the string of the enum in the same column; shares made before keep their role. A commenter reads as a viewer does and writes comments; it changes nothing else (`cookbook-read-only` as before). An editor may comment too.
2. **A comment belongs to a recipe in one cookbook.** `RecipeComments` is in the household that has the cookbook, with the cookbook, the recipe, the text, the writer's account id, the writer's household id and when. It cascades from the cookbook and from the recipe, and has no foreign key to the recipe's place in the cookbook. So the same recipe in two cookbooks has two sets of comments, and two households that share nothing never read each other.
3. **Who reads, writes and deletes.** Any member of a household that has the cookbook, or reads it in any role, reads the comments. Any member of the household that has the cookbook writes, and a reader writes as `Commenter` or `Editor`; a `Viewer` gets `comments-not-allowed` (403). The writer deletes their own comment, also after their household became a `Viewer`; any member of the household that has the cookbook deletes any; anyone else gets `comment-not-yours` (403). A comment is gone for everyone. It cannot be edited.
4. **The order of checks on a write** is the share or cookbook, the recipe in it, the role, then the text, so a household with no right is told `no-such-cookbook` or `no-such-recipe` and learns nothing more. A comment id of another recipe, cookbook or household is `no-such-comment`. The text is trimmed, `\r\n` made `\n`, 1 to 1000 characters, line breaks kept; `comment-invalid` (400) says `blank` or `too-long`. It is plain text and is shown as text, never as markup or links.
5. **Kept and hidden.** Taking the recipe out of the cookbook hides its comments and putting it back shows them. Ending a share keeps what that household wrote and takes away its right to read or delete it. Deleting the recipe or the cookbook deletes them.
6. **Names are read when shown.** A comment keeps ids; the writer's name and the household's name are read from the account and the household when it is listed, and are left out when either is gone ("Someone" in the app).
7. **Where they show.** Under a shared recipe, for every role; a household that only reads sees none of the section when there are no comments. Under the household's own recipe, one part for each of its cookbooks that holds the recipe and either has a household that has accepted a share, or has a comment on this recipe, by cookbook name. Oldest first, no paging. Online only, nothing kept on the device. They are not in the public page, a shared recipe's reading, a saved copy or the export.
8. **The access check of the shared reading** (`InCookbookAsync`) is an internal service in `Interactors/CookbookSharing/` used by both slices; neither calls the other's handler.

## Costs accepted

1. Households that have the same cookbook see each other's names through comments; [ADR 0095](0095-editing-a-shared-cookbook.md) said an editor cannot see who else has it.
2. Nobody is told of a new comment until the activity feed.
3. There is no paging and no limit on how many comments a recipe has.
4. The household that has the cookbook cannot see the comments of a recipe taken out of it, until it is put back.
5. A household whose share ended cannot delete what it wrote.
6. The role is read at the start of a request, as in 0095.

## Not built

The activity feed, any notice or count of new comments, replies and mentions, editing a comment, live updates, comments on a cookbook as a whole, on the public page, in a copy, in the export, offline and over MCP.

## Not chosen

1. **Comments on the recipe itself, across cookbooks.** The same recipe shared with two households would join them in one conversation.
2. **A foreign key to the recipe's place in the cookbook.** Taking a recipe out would then delete its comments, and putting it back would not bring them.
3. **Editing a comment.** Deleting and writing again does it, and nobody has to wonder what an edited comment said before.

Added later: the activity and a count of what is new, see [0099](0099-activity-of-a-shared-cookbook.md).

Added later: on a shared recipe the comments are in a side panel, the button is Send, and one sentence says who sees them, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).
