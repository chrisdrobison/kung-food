# 0049: The shopping list is live: a notice with a version, then a re-read

Date: 2026-12-10. Status: accepted.

## Context

Issue 202, the second slice of the shopping list ([ADR 0048](0048-shopping-list.md), [plan 06](../plans/06-shopping-pantry-collaboration.md) "Sync approach"). A change one member makes shows on the household's other devices within seconds, without a reload. Out of scope: the offline queue and replay, field patches and per-field timestamps, a general change feed with sequence numbers for other entities, presence, live updates for recipes or cookbooks, MCP or webhook notifications, a backplane.

## Decision

1. **A notice and a re-read, not data.** The server sends `{entity: "shopping-list", version}` and each device reads the list again over the API it already has. The notice carries no list data, so it needs no access check of its own beyond who may listen, cannot leak an item, and cannot disagree with what a read returns.
2. **The list has a version.** `ShoppingLists.Version` (bigint, 0 for a list nobody used) goes up by one in the same transaction as every kept change, under the lock that already runs one change per household at a time (ADR 0048, point 9). It is on the domain `ShoppingList` and `ShoppingListView` and on `ShoppingListDetail` as `version`, so every command's answer carries it. A command that is refused, or whose change gives nothing, keeps nothing and does not raise it. Clearing checked items when none are checked is a kept change and does raise it.
3. **A port tells the household.** `IHouseholdNotices.ChangedAsync(householdId, LiveEntity, version)` in `KungFood.Repositories` says "this entity of this household is now at this version". `LiveEntity` (in `KungFood.Domain`) is a closed set; today only `ShoppingList`. Each `ShoppingHandlers` command calls it after the change is kept, so a notice never goes out for a change that was rolled back. The port takes the household id, so household scoping holds (hard rule 5). A notice that cannot be sent is logged and dropped by the adapter and never fails the command: the change is kept and the answer is returned, and the other devices catch up on their next read or reconnect.
4. **The adapter is a data source of its own.** `src/DataSources/KungFood.DataSources.SignalR` holds `HouseholdHub`, the `internal sealed` `SignalRHouseholdNotices` and `AddKungFoodSignalR` (hard rules 13 and 14); it references `Domain`, `Kitchen` and `Repositories` only, so it cannot name a use case. SignalR is in the ASP.NET Core shared framework, so it adds no package. The hub is the household's connection: on connect it joins the group of the household named in its route, and it has no method a client can call. It holds no logic.
5. **Access is the edge's policy.** `Program.cs` (the only file that names a data source) maps the hub with `MapKungFoodLive("/api/households/{householdId:guid}/live")` and `RequireAuthorization(HouseholdMemberPolicy.Name)`. The policy's handler already reads `householdId` from the route and asks the bus (`ResolveCaller`), so a signed-out caller is 401, and a signed-in account that is not a member reads as a household that does not exist, 404, as everywhere else (ADR 0007). No access check is written in the hub. The session cookie authenticates the connection; no token goes in a URL. Membership is checked when a connection is made; a connection already open is not cut when a member leaves (the same is true of a cookie until it expires; a leave feature will have to close it).
6. **WebSockets only, no negotiation.** The server allows only the WebSockets transport and the browser skips the negotiate step, so the connection is one `GET` upgrade with the cookie. This keeps the `X-KF-Request` rule for writes (a negotiate is a `POST`) untouched and needs no fallback in browsers that run the app. Client method `changed`, argument `{entity: string, version: number}` (camelCase). The path and the notice are documented in `src/KungFood.Web/README.md`; the hub is not in OpenAPI.
7. **One instance, no backplane, nothing in the AppHost.** SignalR keeps its groups in memory. The Vite dev server proxy passes WebSockets for `/api` (`ws: true`), which is the only wiring the development setup needed. A second instance would need a backplane (Redis) first.
8. **The web app.** One connection per signed-in session (`features/live/`: `liveHub.ts` makes it, `useLiveStore` keeps it up with automatic reconnect that never gives up and a retry loop for a first connection that fails, `useLiveConnection` ties it to the session). A feature asks the store to hear notices of an entity and every (re)connection. `useShoppingList.follow()` (called by the shopping page while it is open): a notice whose version is higher than the list held makes one read; a version it holds is ignored. A change of this device returns the list with its version, so its own notice is a version it already holds. When the notice arrives before the answer, it is remembered and compared once the answer is in, so a device never reads for its own change but does read when a later change by someone else is in the notice. After every (re)connect the list is read again, because a notice may have been missed. A read that comes back older than the list held is dropped. When the device is online and the connection has been down for more than five seconds, the page shows "Changes from others may be late." with a Refresh button (`data-shopping-live-down`, `data-shopping-refresh`); nothing is shown when all is well. The service worker does not touch a WebSocket and already leaves `/api/` out of its navigation fallback.
9. **A tick shows at once.** Checking an item changes the list held on the device before the server answers, and the answer then replaces it; a refusal puts back what was held unless a newer list arrived meanwhile. The cross-site case is covered by the session cookie being `SameSite=Lax`: a page on another site cannot open the WebSocket with it, and a notice holds no list data.

## Costs accepted

1. Every notice costs each other device one read of the whole list. Fine for a list of tens of items; patches are the change if lists grow.
2. A device that is offline reads the list when it reconnects, not what it missed.
3. Membership is not rechecked while a connection stays open.
4. The test hosts sign in with a test authentication scheme in Web.Tests (the policy, handlers and route are the real ones); the real cookie is used in Integration and Acceptance.

## Left for later

The general per-household change feed with sequence numbers (for recipes, cookbooks, the pantry, MCP, webhooks, CalDAV), field patches with per-field timestamps, the offline queue and replay, presence, a backplane for more than one instance.

## Not chosen

1. **Sending the list or a patch in the notice.** A second way to be wrong, and it needs the access and merge rules the API already has. A read is the one source.
2. **Server-sent events or polling.** SignalR is what plan 06 chose, gives groups and reconnect for free, and is native to ASP.NET Core.
3. **A hub that checks membership itself.** The policy at the edge is the one place access is decided (hard rule 16).
4. **Raising the version in the handler.** It must be in the transaction of the change, under the lock, or two changes could share a number.
