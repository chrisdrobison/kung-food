# Shopping list, pantry and collaboration

## Goal

Answer three problems with existing apps: shopping lists are only useful if a voice assistant can add to them; nothing records what is in the cupboard, pantry, freezer or storage room, so "what can I make with what I have" can't be answered and store trips are wasted; and sharing recipes or co-editing cookbooks has never been done well. The three share data on purpose: the food master table links recipe ingredients, list items and pantry stock, and one per-household change feed carries every edit.

## Shopping list

Decisions:

- Our list is the source of truth. An item has a food, quantity, unit, source recipe(s), store and aisle. Free text ("oat milk") resolves to a food through an alias table; an LLM is used only if no alias matches and a key is available. Unresolved text stays as a plain item.
- Duplicates across recipes merge with unit math, and each merged line keeps its source recipes so removing a recipe removes only its share. Pantry stock is subtracted; "always have" staples (salt, oil) are never added.
- Aisle order is per store and learnable: dragging an item updates that store's category order. Items can be assigned to a store and filtered by it.
- Built ([ADR 0048](../decisions/0048-shopping-list.md), issue 200): one list per household, filled from a recipe page (at the chosen scale, with lines ticked off) and by hand. Lines of the same catalogue food merge into one item that keeps each contribution; amounts add exactly per dimension, or give one estimated total in grams when a weight and a volume can all be weighed from USDA portions, or stay as parts joined with "+". Check off, delete an item, remove a recipe's share, clear checked; the page groups items by the catalogue aisle. Live updates are built too ([ADR 0049](../decisions/0049-live-shopping-list.md), issue 202): the list has a version, the server sends `{entity: "shopping-list", version}` to the household's SignalR group and each device reads the list again when the version is higher than the one it holds, and again after every reconnect. Offline is built too ([ADR 0050](../decisions/0050-offline-shopping-list.md), issue 205): the list is kept on the device and shown offline with a line saying so; check, add by hand and delete made offline show at once, wait in an ordered queue kept on the device, and are sent in order when the connection returns (the `online` event or a live reconnection, or the page opening), after which the list is read once; an added item carries an id made on the device so sending it twice adds it once, a 404 on a tick or delete counts as done, a refused change is dropped and named, and sign-out clears the copy and the queue. Adding a recipe, removing a recipe's share and Clear checked stay online only. Not built: stores and per-store aisle order, dragging, field patches with per-field timestamps (the queue is replayed in order and the last change sent wins; patches become necessary when two members edit the same field of the same thing offline), background sync when the app is closed, the change feed with sequence numbers for other entities, presence, pantry subtraction, staples, connectors and tombstones, moving checked items to a pantry, keeping the list in step when a plan changes. Built too ([ADR 0052](../decisions/0052-shopping-list-from-a-week.md), issue 209): a planned week goes on the list in one change (one version, one notice), each recipe once at the sum of its meals' scales, replacing an earlier share; pantry subtraction and removing a week in one step are not built.
- The list is real-time for the household. The PWA queues edits in IndexedDB offline and replays them on reconnect (built for the shopping list as an ordered queue of whole changes, [ADR 0050](../decisions/0050-offline-shopping-list.md); field patches are not built). Check-off is an idempotent set operation, and offers to move the item into the pantry.
- Connector sync: each item has a stable id, `updatedAt` and a `deletedAt` tombstone; each connector adds `externalId` and `etag`. A connector pulls changes since its sync token, diffs against its last snapshot and merges field by field, last-write-wins on field timestamps. Tombstones persist until every connector has seen them. Unmatched remote items match by normalised name to avoid duplicates, and changes carrying an etag we wrote are ignored (echo suppression).

### Voice assistants: what is actually possible

| Assistant | What works today | Our route | Phase |
|---|---|---|---|
| Claude / ChatGPT voice | Mobile voice calling our MCP tools. ChatGPT write access on consumer plans is unverified. | Primary route | 1 |
| Alexa built-in list | List API removed July 2024; no app can back it | None | n/a |
| Alexa+ | Builders preview (July 2026) accepts MCP servers; lists not mentioned, no GA date | Apply, watch, don't depend | 3 |
| Alexa custom skill | Works by invocation name, but AnyList reports Alexa+ often ignores it since March 2026 | Build only if still reliable | 3 (decision) |
| Google Assistant / Home | Third-party list providers ended 2023; Keep API is Workspace-only | Home Assistant bridge or webhooks | 3 |
| Siri / Reminders | No server API; CalDAV VTODO lists appear in Reminders and Siri can add; sync reportedly flaky | CalDAV VTODO feed, labelled beta | 3 |
| Home Assistant | `todo` entities bridge Alexa lists, Keep, CalDAV, Assist | HA integration or documented REST/webhooks | 3 |
| Instacart | Public API returns a hosted list page; US/Canada only | "Send to Instacart" link, regenerated on change | 3 |

Voice-added text lands in an inbox and is resolved through the alias table before reaching the list.

## Pantry

Decisions:

- Locations are user-defined (cupboard, pantry, fridge, freezer, storage room). One food can be stocked in several.
- Stock is fuzzy by default: have, low, out. Exact amounts are opt-in per item (eggs, flour). Maintenance burden is why people abandon inventory apps, so exact tracking is never required, and the pantry is a soft signal that never blocks a recipe.
- Perishables get default shelf-life by category, and expiry nudges apply only to them. Occasional "still have chicken thighs?" cards keep data fresh.

### Capture flows

Nothing is committed without user confirmation.

1. **Photo.** One or more photos go to a vision model, which returns proposed items with confidence, editable name and level, and crops where available. The prompt asks for clearly visible, label-readable items and counts only where countable. The research found no accuracy benchmark and VLMs over-report, so the user sees a checklist.
2. **Barcode.** `BarcodeDetector` where present (Chromium/Android), zxing-wasm elsewhere. Lookup: local cache, USDA Branded, Open Food Facts.
3. **Receipt photo.** OCR, with an LLM expanding abbreviations, into the same confirm screen.
4. **List check-off** moves items into the pantry.
5. **Cooking** a recipe proposes decrements, with undo.

### Pantry-fit and substitution

Each ingredient of each recipe, matched through the food master table, is on hand, on hand with substitute, or missing. Where exact amounts are tracked they must cover the recipe. Substitutes resolve in order:

1. Curated rules table with ratios and caveats ("buttermilk: milk plus lemon juice, 1:1, rest 5 minutes").
2. Embedding similarity within the same food category, shown as a weaker match.
3. LLM judgement, labelled a suggestion and never counted as a confirmed match.

Recipes sort by fewest items to buy and by use of things expiring soon. Missing items go to the list in one action. The same computation backs an MCP tool and a "what can I make tonight" prompt.

## Collaboration

Model:

- Tenant is the Household; members have accounts and may belong to several households. Eaters (children, say) are profiles without logins holding ratings and dietary flags.
- A recipe lives in one household and can appear in many cookbooks. Cookbooks can be shared with other households by role.
- Public read-only links for a recipe or cookbook use an unguessable, revocable, optionally expiring token, and render schema.org JSON-LD.
- "Save a copy" forks into your household with attribution and a link to the original. Proposing edits back is a later-phase field diff the owner accepts.
- Each cookbook has an activity feed (added, changed, cooked, rated); recipes have comments.

| Role | Read | Comment | Edit recipes | Manage roles, sharing, delete |
|---|---|---|---|---|
| Viewer | Yes | No | No | No |
| Commenter | Yes | Yes | No | No |
| Editor | Yes | Yes | Yes | No |
| Owner | Yes | Yes | Yes | Yes |

Sync approach (the first part is built for the shopping list, [ADR 0049](../decisions/0049-live-shopping-list.md): a version on the list, a notice carrying `{entity, version}` and a re-read; the rest is not built): no CRDT. The server is authoritative; rows carry a version and per-field timestamps; clients send patches of changed fields and the server merges last-write-wins per field and returns canonical state. The UI is optimistic. Every change gets a monotonic per-household sequence number in the change feed, which drives SignalR notifications (`{entity, id, version}`, one group per household), MCP notifications, webhooks and CalDAV sync tokens, so a change made through Claude appears live on household phones. A presence indicator shows who is editing a recipe. One instance needs no SignalR backplane; add Redis when scaling out.

## Behaviour

1. **Merge.** Given two planned recipes need 200 g and 1 cup of flour, when the list is generated, then one flour line shows the combined quantity and names both recipes.
2. **Pantry subtraction.** Given rice is "have", when I generate a list from a recipe using rice, then rice is not added.
3. **Aisle order.** Given I drag bread above milk in the Aldi view, when I reopen the Aldi list, then bread is above milk and the Tesco order is unchanged.
4. **Offline** (built, [ADR 0050](../decisions/0050-offline-shopping-list.md)). Given my phone is offline in the shop, when I check off three items and add one, then they show at once, and after reconnecting my partner's phone shows the same state.
5. **Voice add.** Given Claude voice mode is connected, when I say "add oat milk and limes to my list", then both appear for the household and unrecognised words stay as plain items.
6. **Photo capture.** Given I photograph a shelf, when proposals appear, then nothing is added until I confirm, and I can edit or untick each one.
7. **Barcode.** Given a barcode is not in the local cache, when Open Food Facts has it, then the food is proposed and added only after I confirm.
8. **Substitute.** Given I have milk and lemon, when I open a recipe needing buttermilk, then it shows "on hand with substitute" with ratio and caveat; an LLM-only substitute is labelled a suggestion.
9. **Expiring first.** Given yoghurt is due in two days, when I sort by "uses things expiring soon", then recipes using yoghurt rank first.
10. **Cooking.** Given I mark a recipe cooked, when decrements are proposed, then I can edit or accept them, and undo restores prior stock.
11. **Roles.** Given I am a commenter on another household's cookbook, when I open a recipe, then I can comment but edit controls are absent.
12. **Fork and link.** Given I save a copy of a shared recipe, then it shows attribution and a link to the original and later edits to the original don't change it; and given I revoke a public share link, then it returns not found.

## Open questions

- Can ChatGPT Plus/Pro users call write tools on custom MCP servers? Sources conflict; this decides voice-add for ChatGPT households.
- Alexa+ for Builders: GA date, terms, whether lists are in scope; whether Amazon fixes custom-skill invocation.
- Gemini consumer MCP/connector support is unverified, so Google households rely on Home Assistant for now.
- Kroger cart API terms (user OAuth, `cart.basic:write`) and Walmart cart options were not read from official docs.
- CalDAV VTODO reliability on current iOS, and how much of the protocol to hand-roll.
- No benchmark exists for vision-model quantity accuracy on pantry photos; build a small test set before choosing a model.
- Source and licence for the curated substitution table (not covered by the research).

## Sources

- [05 - External integrations and AI](../research/05-integrations-ai.md): sections 3, 4 and 6.
- [01 - Recipe and meal-planning landscape](../research/01-landscape.md): Grocy, KitchenOwl, Plan to Eat, Samsung Food entries and the gap list.
