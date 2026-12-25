# AccessTokens

A member's access tokens for the MCP server at `/mcp`. Decisions: [ADR 0061](../../../doc/decisions/0061-mcp-server-with-access-tokens.md), [ADR 0062](../../../doc/decisions/0062-mcp-shopping-list-changes.md), [ADR 0063](../../../doc/decisions/0063-mcp-week-plan-tools.md), [ADR 0073](../../../doc/decisions/0073-access-token-expiry.md). The tools and the bearer scheme are in [the web README](../../KungFood.Web/README.md).

## Rules

1. `AccessTokenRules` (Domain) makes the `kf_` secret and its SHA-256, checks a name, and `Holds` decides whether a token has a permission. Only the hash is stored.
2. A member has at most 10 tokens. `IAccessTokenRepository.AddAsync` holds that in one conditional insert under an advisory lock.
3. `ResolveAccessToken` is the one message here with no caller (allow-listed): hash, find, check the member still belongs, touch last-used at most once a minute, answer an `AccessTokenOwner`. The lookup by hash is one of the four that ignore the household filter by name ([ADR 0065](../../../doc/decisions/0065-household-scoping-without-row-level-security.md)).
4. `AccessTokenPermissions` is a set of flags (`ChangeShoppingList` 1, `ChangeWeekPlan` 2, `ChangeRecipes` 4, `ChangeCookLog` 8) in the integer column `Permissions`, default 0, which is read only. A new permission is a new flag and needs no migration. The API carries the names (`AccessTokenMapping`). `CreateAccessToken` sets them.
5. A tool that changes data carries `[Authorize(Policy = McpAccessPolicy.<Permission>)]`. `McpPermissionHandler` asks the bus `CheckAccessTokenPermission`, and `AddAuthorizationFilters()` leaves the tool out of `tools/list` and refuses a call (JSON-RPC -32600) for a token without it.
6. A tool sends the app's own message with the token's caller and adds no logic. `AccessTokenAuthenticationHandler` puts the token's id and name on the request's claims from `AccessTokenOwner`, for a tool that records which token acted. A tool that changes data sends one command that is one repository update.

7. `AccessTokenLifetime` (`Days30`, `Days90`, `Year`, `Never`) is chosen by `CreateAccessToken`, which stores the instant `AccessTokenRules.ComputeExpiry` gives from `TimeProvider` in the nullable column `ExpiresAt`; null never expires, as every token made before it. `ResolveAccessToken` refuses a token from that instant with the same `AccessTokenInvalid` as a revoked one, and a new way a token can stop working is checked there, never in the transport.

## Where things are

`AccessTokensController` serves the member's own token endpoints. Tools: `KungFood.Web/Mcp/` (`RecipeTools`, `PlanTools`, `ShoppingTools`, `*Reply`), mapped by `Hosting/McpHosting.cs` with `MapMcp("/mcp")`. Web app: `features/mcp/` (`ConnectedAppsPanel.vue`, with `AccessTokenList.vue` and `MakeTokenForm.vue`, in the Connected apps panel on `/account`, `connectClaudeSource.ts`, and `connectClaudeText.ts`, which builds the server address and the `claude mcp add` command from the page's origin; the permission choice is `ui/AppCheckboxGroup.vue`).
