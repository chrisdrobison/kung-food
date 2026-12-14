# Roadmap

Status: draft for review, 2026-12-06. Durations are rough guesses for one developer working with coding agents; treat them as relative sizes. Each phase ends with something you can use at home.

## Phase 0: Foundations and proof (about 2 to 3 weeks)

Purpose: remove the two biggest risks before building features.

1. Solution skeleton, CI, Postgres with migrations, architecture tests.
   Aspire AppHost first: `aspire run` starts the full system, and integration and acceptance tests start it through `Aspire.Hosting.Testing`, locally and in CI.
2. Sign-in (passkeys, Google), households, members, eaters. Built: sign-in with a passkey or Google and a cookie session ([ADR 0006](../decisions/0006-identity-stays-in-the-transport.md), [ADR 0015](../decisions/0015-google-sign-in.md)), a household per new account, and an owner's expiring single-use invitation link ([ADR 0014](../decisions/0014-invitations.md)). Also built: eaters with no login, such as a child, are added, renamed and removed on `/account` ([ADR 0058](../decisions/0058-eaters-in-the-web-app.md), issue 221). Also built: an owner renames the household on `/account`, and every member sees the name there (issue 282). Not built: unlinking Google, creating or leaving a household, age or portion size for an eater, turning an eater into a member.
3. ~~Frontend spike~~ Done early: Vue chosen. See [09](09-frontend-spike.md). Remaining Phase 0 frontend work: Vue app skeleton under Aspire, ~~PWA shell~~ (done, [ADR 0011](../decisions/0011-pwa-shell.md)), ~~generated API client~~ (done, [ADR 0009](../decisions/0009-generated-api-client.md)), and an offline cook-mode check on a real iPhone.
4. **Kitchen engine v0**: Quantity model, unit table, practical rounding, with golden tests.
5. Design tokens as a Nuxt UI theme, and our first wrapper components, in the chosen visual direction.
6. `CLAUDE.md`, glossary, architecture diagram, first ADRs.

Exit: a signed-in user sees a hard-coded recipe that scales correctly, on phone and desktop.

Status of the exit check (issue 68): the sample recipe, scale and units controls, offline use and the screen wake lock are built and checked in desktop Chrome with fixtures and a headless browser. Issue 113 later replaced the sample recipe with recipes read from the API. The owner decided on 2026-12-07 to skip [the iPhone check](phase-0-iphone-check.md), so two things are unverified, not passed: offline use after reopening the installed app on a real iPhone, and the screen staying on. The checklist is kept for whenever it is run.

Issue 172 added a recipe's yield, times and notes (kept from an import, edited by hand, versioned) and scaling by servings ([ADR 0035](../decisions/0035-yield-times-and-notes.md)).

Status of the technical checks (issue 2), recorded 2026-12-07: all three passed and no fallback was adopted. Wolverine ([ADR 0001](../decisions/0001-wolverine-for-messaging.md)), the image library ([ADR 0002](../decisions/0002-managed-image-processing.md)) and Aspire testing with its start-up times ([ADR 0016](../decisions/0016-aspire-testing-starts-the-system.md)). The answers are summarised in [the architecture plan](01-architecture.md#answered-in-phase-0).

Still open at the end of Phase 0, none of them a failed check:

1. Nothing blocks on the real-iPhone check: it was skipped by the owner's decision (issue 68, above), and iPhone behaviour stays unverified until someone runs it.
2. A genuine iPhone photo for the image check. The fixtures are Apple-encoded HEIC made from Android JPEGs ([ADR 0002](../decisions/0002-managed-image-processing.md)). The owner supplies it.
3. Real Google credentials for sign-in. Everything so far runs against a stand-in provider; setting up the real client is the owner's one-time step in [the web README](../../src/KungFood.Web/README.md).
4. How small spoon amounts display in the metric view (issue 83). The golden fixtures are the authority for both Kitchen implementations, so it is cheaper to decide before more is built on them.

## Phase 1: Get my recipes in (about 6 to 8 weeks)

Answers frustrations 1, 6, 9, 10, 11.

1. Recipe model, structured editor with groups, versions. Built: a recipe is created, read, updated and listed through the API; the editor has groups, typed ingredient lines with chips for what the parser read, steps, reordering by mouse, touch and keyboard ([ADR 0018](../decisions/0018-sortablejs-for-drag.md)), pasting a block of ingredients with undo, and steps that link ingredient lines with `@` ([ADR 0019](../decisions/0019-step-ingredient-links.md)); every save is kept as a version with a readable history and a restore ([ADR 0017](../decisions/0017-recipe-versions-as-snapshots.md)). Editing, history and restore are online only.
2. Import: URL, pasted text, photo, PDF, Word, Google Drive, Paprika. Review screen, delete a recipe (an imported one too), batch queue. Built: URL, pasted text, a text PDF or Word `.docx` file with one recipe ([ADR 0030](../decisions/0030-importing-an-uploaded-file.md)), and a scanned PDF, a photo or a Word file of pictures read by a vision model ([ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)); several recipes in one file, found by code and chosen from a list with a queue of unfinished imports ([ADR 0032](../decisions/0032-several-recipes-in-one-document.md)); the page's own photo copied privately and offered at review ([ADR 0034](../decisions/0034-the-photo-of-an-imported-recipe.md)); a review screen beside the page where the member corrects the lines the parser was unsure of and saves a recipe that records where it came from ([ADR 0024](../decisions/0024-saving-an-import-with-provenance.md)); a model fills only what the code could not read, and the member confirms it before saving ([ADR 0025](../decisions/0025-model-fallback-for-imports.md)); a draft that looks like a recipe the household has says so ([ADR 0028](../decisions/0028-duplicate-imports.md)); deleting a recipe removes its versions and the saved page and keeps the import as a record ([ADR 0029](../decisions/0029-deleting-a-recipe.md)). Not built: Drive and Paprika. A model fills only the gaps in a page's data and reads ingredient lines the parser doubted; the member confirms before saving ([ADR 0025](../decisions/0025-model-fallback-for-imports.md)). Model gateway: four providers, capability routing, a monthly cap per household ([ADR 0023](../decisions/0023-model-gateway.md)); not built: a household's own key, a usage screen. Not built: RDFa and OpenGraph reading, a headless-browser fetch for JavaScript pages, a preview beside the draft, splitting a scan or photo, camera capture and crop.
3. Image pipeline and phone capture. Built: a photo on a recipe, added from the phone or computer, made into AVIF and WebP sizes with a blurhash placeholder in the background, shown on the recipe and as a thumbnail in the list, replaced and removed, with the editor sending a photo change only when the recipe is saved ([ADR 0033](../decisions/0033-recipe-photos.md), issue 169; [ADR 0036](../decisions/0036-photo-saved-with-the-recipe.md), issue 175). The hero image of an imported page is copied at import and kept as the recipe's photo when the member agrees ([ADR 0034](../decisions/0034-the-photo-of-an-imported-recipe.md), issue 142). Not built: several photos, step photos, crop and rotate, offline photos, a sweep of orphaned blobs.
4. Scaling by servings and factor, US and metric display. Built: a recipe scales by factor and, when it has a yield amount, by servings ([ADR 0035](../decisions/0035-yield-times-and-notes.md)), in US or metric units, the choice kept per recipe on the device. No per-user default yet.
5. Food master seeded from USDA data. Built: a catalogue of foods with other names, category and aisle (over 600, written for the project, not from USDA), matched to ingredient lines by code when a recipe is read and used by search ([ADR 0044](../decisions/0044-food-catalogue.md), issue 192). What a cup, a spoon or one of a food weighs, taken from USDA SR Legacy for 257 foods by a script, kept as exact portions and worked out as an estimated weight on each recipe line when it is read ([ADR 0046](../decisions/0046-food-weights.md), issue 196). The weight view: a third choice of units on a recipe (and in cook mode) that shows grams, estimates marked `~` and said in words, the API's weight scaled exactly in the browser ([ADR 0047](../decisions/0047-weight-view.md), issue 198). Not built: a TypeScript port of the weighing rules (not needed, ADR 0047), a per-user default view, ounces in the weight view, densities as a number, package sizes, nutrition, substitutions, the form of a food, per-household foods and corrections.
6. Cookbooks, tags, search. Built: search over title, ingredient lines, notes and steps, forgiving typos, accents and word forms, with where it matched and an offline search of the recipes kept on the device ([ADR 0037](../decisions/0037-recipe-search.md), issue 177). Tags on a recipe: added in the editor, seen and followed on the recipe, filtered in the list and found by search ([ADR 0038](../decisions/0038-recipe-tags.md), issue 179). Cookbooks: named, ordered collections of recipes, made and filled from the cookbooks pages or the recipe page, reordered by mouse, touch or keyboard, online only ([ADR 0041](../decisions/0041-cookbooks.md), issue 186). Not built: cookbook sections, covers and sharing, other structured filters, semantic search. Also not built: filtering the list by cookbook, cookbooks in export, renaming or merging tags, 'any of' tag filtering, searching cook-log notes.
7. Basic cook mode. Built: one step at a time in large type with that step's ingredients at the chosen scale, large Back and Next (also keys and swipe), the whole list with check-offs, the screen kept on, resume, offline for a recipe already opened ([ADR 0039](../decisions/0039-cook-mode.md), issue 182). Timers found in step text, several at once, kept for the session, with a sound and vibration when one ends ([ADR 0040](../decisions/0040-cook-mode-timers.md), issue 184). Not built: a scale control in cook mode, voice, an alert when the app is closed (push). Still open from phase 0 and this slice: the sound and the locked-screen behaviour on a real phone. Still open from phase 0: the offline cook-mode check on a real iPhone.
8. Export: JSON-LD and full archive. Built: a recipe downloads as schema.org JSON-LD with its source link, and the household as a streamed zip (recipes, every kept version, photos, cookbooks in order, README and manifest), both from the web app ([ADR 0042](../decisions/0042-export.md), issue 188). An archive is brought back in from `/account` as a background restore that adds the recipes, photos and cookbooks the household lacks, with new ids and no kept versions ([ADR 0043](../decisions/0043-bringing-an-archive-back-in.md), issue 190). Not built: saved import pages and account data in the archive, kept versions on restore, archives from other apps, Cooklang, a scheduled or emailed export.

Exit: your recipes from Drive, ReciMe and Skylight live in Kung Food and read better than where they came from.

## Phase 2: Plan and shop (about 5 to 6 weeks)

Answers frustrations 2, 3, 4 (in part).

1. Cook log and eater verdicts. Built: a recipe can be recorded as cooked (date, exact scale, note, a verdict per eater), shown on the recipe and in the list, from the recipe page and from cook mode, online only ([ADR 0045](../decisions/0045-cook-log.md), issue 194). The prompt after a planned meal is built on `/plan` ([ADR 0054](../decisions/0054-how-did-it-go.md), issue 213). Not built: a prompt outside the plan page, export and archive of the log.
2. Week planner: constraints, solver, explanations, leftovers. Built: a week plan filled by hand, one per household and week (starting Monday), with a recipe at a scale or eating out, eaters and a note, moved by mouse, touch and keyboard, online only ([ADR 0051](../decisions/0051-week-plan-by-hand.md), issue 207). A week's recipes go on the shopping list in one step ([ADR 0052](../decisions/0052-shopping-list-from-a-week.md), issue 209). Leftovers of an earlier recipe meal of the same week are planned by hand, after their source, with the source's scale offered ([ADR 0053](../decisions/0053-leftovers-in-the-week-plan.md), issue 211). A planned recipe meal asks "How did it go?" after its day and the answer is a cook log entry or "not cooked" ([ADR 0054](../decisions/0054-how-did-it-go.md), issue 213). Suggested meals for the empty days of a week, picked by code from verdicts, time since cooked and last week, shown with reasons and alternates and added only on accept ([ADR 0055](../decisions/0055-suggest-meals-by-code.md), issue 215). Foods an eater does not eat (allergy or avoided, by catalogue food) are kept per eater, named on a recipe and left out of suggested meals ([ADR 0057](../decisions/0057-foods-an-eater-does-not-eat.md), issue 219), and a planned meal on `/plan` names what its own eaters do not eat ([ADR 0059](../decisions/0059-food-warnings-on-the-week-plan.md), issue 223). Not built: other constraints (diet labels, time per night, variety, overlap), the solver, a model's explanations, lock and regenerate, leftovers across weeks or checked against yields, live updates, pantry subtraction. Leftovers are checked for order only; the source's scale is offered, not checked, until the solver exists.
3. Shopping list: merge, aisles, real-time household sync, offline. Built: one list per household, filled from a recipe and by hand, items merged by catalogue food with each contribution kept, exact amounts or one estimated total in grams, check off, remove a recipe's share, clear checked, grouped by aisle ([ADR 0048](../decisions/0048-shopping-list.md), issue 200). Real-time household sync is built for the list: a notice and a re-read over SignalR, with a version on the list ([ADR 0049](../decisions/0049-live-shopping-list.md), issue 202). The list also works offline ([ADR 0050](../decisions/0050-offline-shopping-list.md), issue 205): it is kept on the device, ticks, hand-added items and deletes made offline are queued and sent in order when the connection returns, an added item sent twice is added once, and sign-out clears both; adding a recipe, removing its share and Clear checked stay online only. Not built: stores and per-store aisle order, field patches with per-field timestamps, background sync when the app is closed, the general change feed, pantry subtraction, staples, connectors. A list built from a planned week by hand is built ([ADR 0052](../decisions/0052-shopping-list-from-a-week.md), issue 209). Also not built: dragging, presence, moving checked items to a pantry, keeping the list in step when a plan changes.
4. MCP server with OAuth and the first tool set; connect Claude and ChatGPT. Built: `/mcp` on the main host, stateless Streamable HTTP, with read-only tools (`search_recipes`, `get_recipe` at an exact scale, servings and units, `get_week_plan`, `get_shopping_list`) reached with an access token a member makes on `/account` under "Connect Claude" (shown once, only its hash kept, revoked at once, ten per member), never with the session cookie ([ADR 0061](../decisions/0061-mcp-server-with-access-tokens.md), issue 227). Also built ([ADR 0062](../decisions/0062-mcp-shopping-list-changes.md), issue 229): a token has a permission chosen when it is made, *Read only* (the default; every earlier token) or *Read and change the shopping list*, and only the second is offered `update_shopping_list` (up to 50 entries of add, check, uncheck and remove in order, one notice; removing needs `confirm: true` or the whole call changes nothing). Also built ([ADR 0063](../decisions/0063-mcp-week-plan-tools.md), issue 231): permissions are a set (`ChangeShoppingList`, `ChangeWeekPlan`; chosen as checkboxes on `/account`), every token sees `propose_week_plan` (the app's own proposal for the empty days from today on, saving nothing), and a token with `ChangeWeekPlan` also sees `commit_week_plan` (1 to 21 meals added in one change, all or nothing with each refused entry named, a scale, eaters and a note each; it never moves or removes a meal). Also built ([ADR 0064](../decisions/0064-mcp-save-recipe.md), issue 233): a third permission, `ChangeRecipes`, and `save_recipe` for a token that has it: it makes a recipe from ingredient lines as a cook writes them (read by the server with the pasted-text import's parser, naming the lines it could not read and any look-alike recipe, saved anyway), recording the token's name and an optional `sourceUrl` as where the recipe came from (shown on the recipe page), or replaces a whole recipe given the version `get_recipe` returned, kept as a version; it never deletes or touches the photo. Not built: OAuth and so the claude.ai and ChatGPT connectors, `import_recipe`, `log_cook`, the other tools that change data, `validate_plan`, `get_planning_context`, the pantry and cookbook tools, token expiry, changing a token's permissions.
5. Meal plan calendar feed. Built: one secret address per household, turned on, replaced and turned off from `/plan` (online only), serving the planned meals from four weeks back to twelve weeks ahead as all-day events ([ADR 0060](../decisions/0060-calendar-feed.md), issue 225). Not built: a feed per member, times of day and alarms.

Exit: you plan a week in ten minutes, in the app or by talking to Claude, and shop from the list.

## Phase 3: Use what I have (about 5 to 6 weeks)

Answers frustrations 5, 7, 8, 12, 13.

1. Pantry with locations, fuzzy stock, photo, barcode and receipt capture.
2. Pantry fit on every recipe, substitutions, "what can I make".
3. Pantry-aware planning.
4. Scale by anchor ingredient, weight view, scale modes.
5. Shared cookbooks with roles, share links, save-a-copy with attribution.
6. AI cookbook organisation proposals.
7. Sub-recipes.

Exit: the planner prefers what is in the house, and another household co-edits a cookbook with you.

## Phase 4: Reach and polish (open-ended)

1. Voice routes: CalDAV feed, webhooks, Home Assistant, Alexa decision.
2. Browser extension and share-target import; email-in.
3. Inline widgets in Claude and ChatGPT; directory listing.
4. Other app importers (Mealie, Tandoor, Copy Me That).
5. Suggestions workflow on shared recipes.
6. Nutrition, printable cookbooks, holiday menus.

## Tracking

Created 2026-12-06:

- Project: https://github.com/users/chrisdrobison/projects/3, with a `Phase` field to group by.
- One epic issue per numbered item above (issues 1 to 35), labelled `epic` plus a module label, in a milestone per phase.
- Phase 0 has one epic that is not in the list above: the technical checks from ADRs 0001 and 0002 and the Aspire testing check (issue 2). The Google Drive and Paprika importers are separate epics from the main import pipeline.

Before work starts on an epic, split it into slice issues small enough for one pull request. Each slice carries its Given/When/Then scenarios from the plan as acceptance criteria.

Phase 0 is split: issues 36 to 69, labelled `slice`, each a sub-issue of its epic with its dependencies listed. Slices with no dependencies, where work can start: 36 (solution and dependency rules) and 62 (glossary).

## Decisions needed before Phase 0 starts

1. ~~Frontend~~ Decided: Vue with Nuxt UI. See [ADR 0003](../decisions/0003-vue-frontend.md).
2. ~~Visual direction~~ Decided: Mise layout, Market colours, Night Kitchen for cook mode and dark theme. See [07](07-ux-design.md).
3. Hosting model: one hosted multi-household instance (assumed), or self-host only.
4. Hosting target, which decides the available Postgres extensions.
5. A real Paprika export file, if you have one, and a few sample ReciMe PDFs and Skylight screenshots for import fixtures.
