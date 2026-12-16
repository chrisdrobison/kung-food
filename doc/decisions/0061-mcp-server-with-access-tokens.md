# 0061: MCP server with access tokens

Date: 2026-12-12. Status: accepted.

## Context

Issue 227, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). A household wants its own Claude to read its recipes, plan and shopping list ([plan 05](../plans/05-ai-mcp-and-planning.md)). The official C# SDK (`ModelContextProtocol.AspNetCore` 2.4.1) serves MCP over Streamable HTTP. The full design says OAuth 2.1 with our own authorization server, which is a large piece (metadata documents, PKCE, client registration, refresh rotation, consent screens) and not needed to make the first tools useful: Claude Code and other clients take a fixed `Authorization` header. Out of scope: OAuth, every tool that changes data, a connector for claude.ai or ChatGPT (both need OAuth), pantry and cookbook tools, and any model call.

## Decision

1. **Read-only tools first.** `search_recipes`, `get_recipe`, `get_week_plan` and `get_shopping_list`. Each has a title, a description, and the hints read-only true, destructive false, open-world false, idempotent true, and an output schema with structured content beside readable text. A tool only sends an existing query through the Wolverine bus and maps the answer. One query is new, `GetScaledRecipe`, because no server-side scaled read existed: scale and units come from the Kitchen engine, never from the tool or a model, and an estimated weight is marked `~` and said in words to be an estimate.
2. **Tokens, not OAuth, for now.** A member makes an access token on `/account`. A token is `kf_` and 43 URL-safe characters (256 bits). It is shown once; only its SHA-256 is stored, with the account id, household id, a name, when it was made and when it was last used. At most 10 per member per household (checked in one statement under an advisory lock, so two requests cannot pass the limit). Last-used is written at most once a minute. A member lists their own tokens and revokes one; revoking works at once because every request looks the hash up.
3. **`/mcp` accepts only `Authorization: Bearer <token>`.** An authentication scheme `AccessToken` and the policy `McpAccess` in `KungFood.Web/Auth/`; the policy names the scheme, so the session cookie, the default scheme, is never consulted for `/mcp`, and a test proves that a signed-in session alone gets a 401. No token, a malformed one, an unknown one, a revoked one and one whose member has left the household are one 401 with `WWW-Authenticate: Bearer` and one body. A token does not open `/api`: the cookie scheme stays the default there.
4. **The lookup goes through the bus.** `ResolveAccessToken` is a message with no caller: it hashes the text, finds the owner, checks the member still belongs to the household, touches last-used and answers an `AccessTokenOwner`. The web scheme then asks `ResolveCaller` for the `Caller`, so only the household handlers make one. Every tool reads that caller from the request, so a tool call is scoped to the token's member and household like any other command or query.
5. **Row-level security as for invitations and the calendar feed** ([ADR 0013](0013-row-level-security.md), [0060](0060-calendar-feed.md)). `AccessTokens` has forced row-level security with the household policy and a `SELECT`-only `find_by_secret_hash` policy that shows the row whose hash equals the transaction-local setting `kungfood.access_token_hash`. `IAccessTokenRepository.FindAsync` and `ResolveAccessToken` are in the household-scope allow list with their reasons.
6. **Stateless HTTP.** `Stateless = true`: no session, no server-sent events from the server, every request carries its token. `GET /mcp` is not the web app's page: the SPA fallback leaves `/mcp` alone.
7. **Errors.** A bad input (a malformed id, a bad fraction, unknown units, a date that is not a date, a limit out of range, servings for a recipe with no yield amount, an unknown recipe) is a tool error (`isError`) whose message says what to do, never an exception.
8. **The web app: a "Connect Claude" section on `/account`.** Online only. A name field and "Make a token"; just made, it shows the token, the server address (the page's origin and `/mcp`) and the command `claude mcp add --transport http kung-food <address> --header "Authorization: Bearer <token>"`, each with a Copy button, and says it is shown once. A plain warning says whoever holds a token can read the household's recipes, plan and shopping list, and that revoking stops it at once. The list shows name, made on, last used or "never used" and Revoke, which asks first. (Added later: see [0089](0089-account-and-import-in-rows.md): "Make a token" opens a dialog; the made token is shown on the page, each token is a row with a menu for Revoke.)
9. **HTTP.** `AccessTokensController` under `/api/households/{h}/access-tokens`, household member policy: `GET` 200 a list of `{id, name, createdAt, lastUsedAt}`, `POST {name}` 201 `{id, name, createdAt, secret}`, `DELETE {tokenId}` 204. Problems (in [problems.md](../problems.md)): `access-token-name-invalid` (400), `access-token-limit-reached` (409), `no-such-access-token` (404).
10. **The archive does not hold them.** A token is a standing credential, not household content; "Download everything" leaves it out and a restore never makes one.

## Costs accepted

1. A token is a bearer secret in a command line and in a client's config file. Whoever has it reads the household's recipes, plan and shopping list as that member until it is revoked. It cannot change anything.
2. A token does not expire (added later: see [ADR 0073](0073-access-token-expiry.md)). A member who stops using one must revoke it. There is no per-token scope and no audit trail beyond last-used, to within a minute.
3. claude.ai and ChatGPT connectors need OAuth and cannot use this yet. Claude Code, and other clients that send a fixed header, can.
4. Every `/mcp` request does a hash lookup, a membership check and, at most once a minute, a write. At household scale this is small.
5. "The current week" is counted from the server's UTC date, as for the calendar feed; a caller far from UTC can ask for a date.
6. A recipe line with an amount but no matched food shows its original text, as the web app does, so at a scale other than 1 the written amount in the text can repeat the original one.

## Not chosen

1. **OAuth first.** It would block the first tools on the largest piece of the design. Tokens give the same read access to the people who can use a fixed header, and OAuth can sit beside them later with the same `Caller` at the end.
2. **Reusing the session cookie for `/mcp`.** A cookie is sent by a browser without being asked, so a page could make a signed-in member's browser call the server. `/mcp` takes only an explicit header.
3. **Storing the secret so it can be shown again.** A stolen database would then hold every working token.
4. **A tool per REST endpoint.** Fewer, well-described tools suit a model better ([plan 05](../plans/05-ai-mcp-and-planning.md)).
5. **Write tools in the same change.** Each needs propose and commit, confirmation and an undo story of its own.
