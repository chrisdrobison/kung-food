# 0062: MCP shopping list changes

Date: 2026-12-12. Status: accepted.

## Context

Issue 229, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0061](0061-mcp-server-with-access-tokens.md) gave a member's assistant four read-only tools and left every tool that changes data for later. "Add milk to the list" is the first thing people ask of an assistant, and the shopping list is the smallest place to start: the app already has commands for adding by hand, checking and deleting ([ADR 0048](0048-shopping-list.md)), merging by catalogue food, versions, and a notice to the household's devices ([ADR 0049](0049-live-shopping-list.md)). Out of scope: OAuth, other write tools, adding a recipe to the list through MCP, clearing checked items, changing a token's permission and any model call.

## Decision

1. **A permission on the token.** `AccessTokenPermissions` is a flags enum in the domain: `ReadOnly` (0, the default) and `ChangeShoppingList` (1). It is chosen when the token is made on `/account` and cannot be changed; to change it a member revokes the token and makes another. `AccessTokens` gets an integer column `Permissions`, not null, default 0, so every existing token is read only and a row inserted without the column is too. A later permission is a new flag and needs no rewrite. The API takes `permission` (`ReadOnly` or `ChangeShoppingList`, read only when left out) on `POST` and returns it in the list and the made token. An undefined permission is `access-token-permission-invalid` (400).
2. **The token's permission reaches a tool as a policy.** `ResolveAccessToken` answers it in the `AccessTokenOwner`; `AccessTokenAuthentication` puts it on the principal as a claim. The tool carries `[Authorize(Policy = "McpChangeShoppingList")]` and the server calls `AddAuthorizationFilters()`, a documented feature of `ModelContextProtocol.AspNetCore` (read from the package's XML documentation, 2.4.1): a tool the policy fails is left out of `tools/list`, and a direct `tools/call` is a JSON-RPC error (`-32600`, "Access forbidden: This tool requires authorization."), not a tool result. The policy's handler asks the bus `CheckAccessTokenPermission`; the decision is `AccessTokenRules.Holds` in the domain, run by an interactor ([hard rule 16](../../CLAUDE.md)). So a read-only token sees exactly the four read tools and a changing token sees five.
3. **One tool, `update_shopping_list`, one batch.** Up to 50 entries applied in order: `add` (text as a member would type it), `check` and `uncheck` (item id as `get_shopping_list` gives it, which now shows each id in its text too), `remove` (item id). It answers, per entry, `added`, `joined` (an add that went onto an item already on the list), `checked`, `unchecked`, `removed` or `refused` with a reason (blank or too long text, an id that is not an id, an id the list does not have), then the list as it now stands, as text and structured content. One entry failing does not stop the others. No entries, or more than 50, is a tool error and changes nothing.
4. **Through the same rules as the app.** The tool sends one `UpdateShoppingList` command. Its handler applies `ShoppingBatch` (domain), which calls the same `ShoppingEntries.FromText` (parser and catalogue match) and `ShoppingListRules.Add`, `SetChecked` and `Delete` as the app's commands, inside one `IShoppingListRepository.UpdateAsync` as the token's member and household. A batch is one version and one notice to the household's devices; a batch that changed nothing is neither. The tool does no quantity arithmetic and calls no model.
5. **Removing needs `confirm: true`.** The tool is annotated destructive (not read-only, not open-world, not idempotent). When any entry is a `remove` and `confirm` is not true, the whole call changes nothing, the other entries included, and the answer names the items the removals would take off and says to call again with `confirm: true`. The description tells the model to ask the person first. Confirming applies every entry. Check and uncheck are reversible and need no confirmation.
6. **The web app.** On `/account` under "Connect Claude", making a token offers a radio group, "What the token may do": "Read only" (chosen) or "Read and change the shopping list", with a sentence under it saying what the chosen kind can do. The token list shows each token's permission. The explanation and the warning no longer promise that a token only reads: the warning says whoever holds a token can read, and that one made to change the shopping list can also add, check off and remove. The server instructions string says most tools only read and names the one that does not. The radio group is a new `ui/AppRadioGroup.vue` wrapper over Nuxt UI.
7. **Errors.** Each entry's refusal is data in the answer, not an exception. A call outside 1 to 50 entries and a read-only token are the only refusals of the whole call.

## Costs accepted

1. A changing token can remove items from the shopping list, and `confirm` is a convention the model follows, not a check that a person agreed: a model that sends `confirm: true` unasked removes. The destructive hint lets clients ask the person themselves, and removal can be redone by adding the item again, but amounts and which recipes asked for it are lost.
2. A token's permission cannot change. A member who wants more makes another token and revokes the old one.
3. An add made through the tool merges by catalogue food exactly as in the app, so "2 litres oat milk" can join an item already there; the answer says so (`joined`).
4. A call that the SDK refuses for a read-only token is a protocol error, not a tool error, so a client shows it as a failed request. A client that obeys `tools/list` never makes it.
5. Concurrent calls from two assistants are serialised by the list's row lock, as app changes are; one version per batch.

## Not chosen

1. **Listing the tool for everyone and refusing in the tool.** The SDK can filter per request, so a model is never offered what it cannot use.
2. **A tool per action.** One batch tool means one notice, one version and fewer round trips ("add these five things").
3. **Checking the permission in the tool.** The decision is in the domain and the interactor, reached by a policy, like every other access check.
4. **Making the existing tokens able to change the list.** A token made when it could only read stays read only; nobody gains power they did not choose.
5. **Idempotent adds with a client id.** The app does this for offline queues; an assistant has no queue, and a repeated add is visible in the answer.
