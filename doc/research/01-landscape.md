# 01 - Recipe / meal-planning landscape (as of Dec 2026)

Method: web search + page fetches. Vendor-written comparison pages (Cooklang blog, Ration blog, RecipeSage "alternatives", Eat This Much blog) are biased; flagged where used.
Tags: **[V]** verified from a primary/official source, **[S]** secondary/vendor/third-party only, **[U]** unverified / background knowledge / conflicting.

## 1. Answers to the specific questions

### 1.1 Getting data OUT (importer design)

| App | Bulk export? | Format | API | Notes / importer implication |
|---|---|---|---|---|
| **ReciMe** | No official bulk export found | Per-recipe PDF only (help center, updated Mar 2026) [V] https://recime.app/help/en/articles/11626121-can-i-print-or-export-my-recipes | None official. A third-party Chrome extension "Recime Recipe Exporter" reads recipes via ReciMe's private API using the logged-in session and prints to PDF by cookbook [S] (18 users, unknown dev - do not rely on it) | Realistic importers: URL re-import from the stored source link, or PDF/photo OCR via our AI import. Ask users to share the original link. |
| **Skylight** | No export found in any help article [U: absence of evidence] | n/a | None found | Import-only (email "Sidekick", photo, URL). Treat as: user photographs/screenshot or forwards; we offer URL/photo/PDF import. https://skylight.zendesk.com/hc/en-us/articles/47278643288091 |
| **Paprika** | Yes | `.paprikarecipes` (zip of per-recipe gzipped JSON; fields `name, ingredients, directions, servings, source_url`...; images embedded as base64) + HTML export [S: Cooklang migration guide + Tandoor docs agree on gzip/JSON; other source says HTML-in-zip, conflicting -> inspect real file]. Menu path conflicts (File > Export vs Settings) [U] | Unofficial reverse-engineered sync API (`paprika-recipes` PyPI, bojanrajkovic/paprika-exporter) [S]. Paprika's ingredients are free text, no structured units [S] | **Must-have importer.** Most other apps (Tandoor, Mealie, Mela, AnyList, Plan to Eat, Deglaze, Meal Plan Vault) already import it. https://docs.tandoor.dev/features/import_export |
| **Mealie** | Yes | Recipe JSON (schema.org-like with `recipeIngredient` objects incl. `display`, `recipeInstructions`), bulk zip of JSON (+images), foods/units JSON, full backup zip [V] https://mealie.io/documentation/getting-started/features ; field details [S] https://cooklang.org/blog/28-migrating-recipes-to-cooklang/ | Full OpenAPI REST, API tokens [V] | Best-quality structured source: ingredients already parsed to food+unit+qty+note. Support both bulk zip and live API pull. |
| **Tandoor** | Limited: own ZIP, Saffron, RecipeSage; PDF export removed; iCal meal-plan feed [V] https://docs.tandoor.dev/features/import_export | Tandoor ZIP (JSON+images) | REST (DRF + drf-spectacular OpenAPI), token/session auth [V/S] | Import via ZIP or API (`/api/recipe/`). Steps carry linked ingredients (see 2.1). |
| **AnyList** | **No bulk export** (only email/print one-by-one) [S: competitor page] https://recipesage.com/alternatives/anylist/ | n/a | No public API; reverse-engineered libs (`codetheweb/anylist` Node, `anylist_rs`) [S] ; a vendor says AnyList support declined a public API in 2023 [S] | Only route = unofficial API client or per-recipe email/print/URL. Low priority; offer "paste URL / paste text". |
| **Copy Me That** | Yes, manual | HTML export (single HTML file of repeated recipe entries; there is a second option, not identified) [S] https://andrewpetz.pages.dev/2024/11/25/importing-recipes-from-copy-me-that-to-paprika.html ; Plan to Eat, RecipeSage, Tandoor, Mealie, Paprika import it [V] | No public API found [U] | Need an HTML parser (likely schema.org/microdata inside; verify on a real file). |
| Mela (bonus) | Yes | `.melarecipes` (archive of `.melarecipe` JSON; encoding disputed: plain JSON vs base64 JSON) [S] https://docs.recipesage.com/docs/tutorials/settings/import/mela/ | none | Tandoor notes nested archives need extraction. |
| Crouton (bonus) | Yes | zip of `.crumb` JSON per recipe [S] https://docs.recipesage.com/docs/tutorials/settings/import/crouton/ | none | |
| Plan to Eat (bonus) | Yes | export file (txt/xml per their help) [U]; https://learn.plantoeat.com/doc/export-your-recipe-book | none official; community MCP exists | |
| Mealime | **No export; shut down Oct 21, 2026, data deleted** [V] https://www.mealime.com/closing | - | - | Users migrating from it have only whatever they saved. |
| KitchenOwl | household JSON export [S] | OpenAPI (docs.kitchenowl.org, unverified) | | |
| Cooklang | files are the format | `.cook` plain text | CookCLI server | |

Universal fallback for importers: schema.org Recipe JSON-LD, plus our own AI "paste/upload anything" path.

### 1.2 Existing MCP servers / ChatGPT / Claude integrations

Almost entirely community or small-vendor; no major incumbent (Paprika, AnyList, Samsung Food, Plan to Eat, Mealie, Tandoor) has an official MCP server. (Source: Ration's own 2026 comparison - vendor-biased - https://ration.mayutic.com/blog/best-meal-planning-mcp-servers , plus individual READMEs.)

| Server | Official? | Tools exposed |
|---|---|---|
| **Meal Plan Vault** (hosted, https://www.mealplanvault.com/mcp) | Official, vendor [V] | 61 tools: recipes (list/get/create/update/delete, `import_recipe_from_url`, `find_recipes_with_ingredients`), cookbooks (+share links), household diets, meal plan (`get_meal_plan_week`, `plan_starter_week`, `set_meal_plan_entry`, `copy_meal_plan_week`, history, share), holiday menus, nutrition, **meal prep** (`plan_meal_prep`, `list_meal_preps` w/ use-by), grocery lists by aisle (`create_grocery_list` from plan, `price_grocery_list`), stores (sale items, `find_recipes_on_sale`, fill cart), pantry (list/add/update/move groceries to pantry). Free tier includes MCP w/ 30 agent writes/mo. |
| **Ration** (hosted) | Official, vendor [S] | 59 tools: inventory, meals, planning (`match_meals`, `propose_manifest_plan` -> `commit_manifest_plan` two-phase), supply, `consume_meal`, nutrition. OAuth 2.1 + DCR + PKCE; destructive tools need `confirm:true`. |
| **Cuoco** (iPhone app, hosted connector) | Official [S] | search/save recipes, plan meals, shopping list; one-command install for Claude Code/Codex/Cursor. https://mcpservers.org/servers/get-cuoco-app-recipe-app-for-chatgpt-and-claude |
| **Deglaze** | Official [S] | connector URL for Claude/ChatGPT/Gemini over recipe library, grocery list, meal plan. https://www.deglaze.app/ai-recipe-assistant |
| **CoPantry** | Official [S] | recipes + meal planning, listed in Claude/ChatGPT directories. |
| **recipe-mcp** (OSS) | OSS [S] | multi-source recipe search, dietary adaptation, scaling, meal plan. Docs inconsistent. https://github.com/recipe-mcp/recipe-mcp |
| **Mealie** community (`rldiao/mealie-mcp-server`) | Community [V README] | 62 tools: recipes (get/create/`import_recipe_from_url`/update/`add_recipe_note`/`duplicate_recipe`/`mark_recipe_last_made`/image upload/categories+tags), shopping lists (15 CRUD + `add_recipe_to_shopping_list`), categories, tags, foods, units, tools, `parse_ingredients`, meal plans (`create_mealplan_bulk`, `get_todays_mealplan`); optional `import_recipe_with_ai`. Others: `ni-c/mealie-mcp` (52 tools, in official MCP registry), `mcp-mealie` (PyPI). |
| **Tandoor** community (`Cliftonz/tandoor-recipe-mcp`) | Community [S] | 306 tools (46 visible by default), read-only pantry resource, prompts "plan the week", "what can I make tonight"; preview tools for cascading deletes. Tool-count bloat flagged as a risk. |
| **Paprika** community (`bojanrajkovic/mcp-paprika`) | Community [S] | recipes, pantry, grocery, meal planner; needs your Paprika password. No official. |
| **Plan to Eat** community (`alex-zwingli/plan-to-eat-mcp`) | Community [S] | recipe book, planner, freezer, shopping list. |
| **AnyList** | none (vendor claims "no MCP") [S] | - |
| **Instacart** | Official, developer-focused [S] | 2 tools: create recipe page, create shopping-list page; also a ChatGPT app (not MCP). |
| **Samsung Food** | none found [S] | - |
| Grocy | no MCP found [U]; API is generic `/objects/{entity}` w/ `GROCY-API-KEY`, no official OpenAPI [S] https://jentic.com/apis/grocy |

MCP design lessons: two-phase propose/commit for plans; `confirm` flag on destructive tools; read-only vs write quota; resources for pantry state; curated tool set (~20-40) rather than 300; prompts such as "what can I make tonight".

## 2. Per-app findings

### 2.1 Tandoor Recipes (self-host, AGPL)
- Well: most feature-dense; importers for 20+ apps (table in 1.1 source); nutrition/price computed from foods; per-step ingredient linkage and step "headers"; keywords; private recipes, share links, 4 roles; supermarket-category shopping list sorted per supermarket, supermarket quick-select; iCal meal-plan export; AI import (text import 2.0-alpha-2), AI step/ingredient sorter and AI food-properties import (2.2.4); Vue 3 rewrite (2.0), open-data wizard. [V/S] https://docs.tandoor.dev , release notes via https://newreleases.io/project/github/TandoorRecipes/recipes/release/2.2.4
- Badly: heavy setup (Postgres), dense UI, basic permissions, export narrow (import prioritised), PDF export removed, timeouts on big exports. [V/S]
- Copy: ingredient-to-step linking; per-supermarket category order; "space" model; open-data seeding of foods/units.

### 2.2 Mealie (self-host)
- Well: polish; cook mode with ingredients beside each step [S]; AI import from URL, **video (audio transcription)**, photos, pasted text; cookbooks as saved filters (categories/tags/tools/foods/labels); planner with drag-drop, "Note" entries for leftovers/eating out, per-recipe serving size feeding the shopping list, **random-pick rules** by tag/category/food/day/meal-type; households inside groups (recipes shared, plans/lists separate); shopping lists with labels; iCal feed; notifiers via Apprise; webhooks; recipe actions (e.g. Bring! deep link); parsed food/unit data model; migration importers (Tandoor, Nextcloud, Paprika, Chowdown, Plan to Eat, Recipe Keeper, Copy Me That, My Recipe Box, Cook'n). [V] https://mealie.io/documentation/getting-started/features
- Badly: DB in Docker volume (not greppable), ~10-day releases that sometimes change behaviour, no automatic backups, no official native app, no pantry stock tracking. Users still ask for scaling polish, side-by-side units (g next to cups) [S]. https://mealie.io/news/surveys/2024-october/q12/ (fetch redirected; not read)
- Copy: random-rule planner, leftovers-as-note, households/groups split, webhook/notifier events.

### 2.3 KitchenOwl (self-host, Flutter native apps)
- Well: household-first; real-time shared shopping list, partial offline; expense tracking; Home Assistant integration. [V README]
- Badly: simplest recipes/planner; reportedly imports only its own JSON [S, unverified]; web UI secondary. 
- Copy: real-time list sync; household expense split (niche).

### 2.4 Grocy
- Well: true stock management (locations, best-before, min stock, consume/open/purchase), per-recipe fulfillment check ("do I have everything / what is missing -> add to shopping list"), chores/equipment; generic REST over entities with API key. [S: grocy-py, Jentic] https://iamkarlson.github.io/grocy-py/reference/managers/recipes
- Badly: recipe UX is secondary, no official OpenAPI [S], steep data-entry burden for pantry (barcode apps required).
- Copy: recipe "fulfillment" with partial/missing ingredient calc; stock units with conversion; low-stock -> shopping list.
- Other claims (features list, Barcode Buddy) from background knowledge [U].

### 2.5 Cooklang (markup + ecosystem)
- Well: plain-text `.cook` (git-able, grep-able); `@ingredient{qty%unit}`, `#cookware{}`, `~timer{}`, `>> key: value` metadata, sections via `= Section`, recipe-in-recipe references (`@./path/to/recipe{}`), `.menu` files for meal plans with `./recipe{multiplier}` references; `aisle.conf` (store-section ordering of ingredients, unmapped -> "Other", `cook doctor aisle`), `pantry.conf` (on-hand with qty/expiry/low-stock; shopping list subtracts), CookCLI (`shopping-list -a -p`, scaling, local web server), mobile app reading the same synced folder, Obsidian/VS Code plugins. [V] https://cooklang.org/docs/spec/ , https://cooklang.org/docs/conventions/ , https://github.com/cooklang/CookCLI
- Badly: no built-in URL scraper (hosted Cookify/CLI), no multi-user/roles, no drag-drop planner, authoring friction for non-technical household members. [S, author-biased]
- Copy: ingredient-reference syntax = structured step-ingredient linking with qty per step; aisle.conf and pantry.conf as plain data; menu-as-recipe-of-recipes; canonical metadata keys; export to `.cook` as a portability promise.

### 2.6 Paprika 3 / Paprika 4
- Well: the benchmark: reliable browser clipping, offline native apps (iOS/Android/Mac/Win), pantry, meal planner, grocery by aisle, scaling **and single-ingredient rescale** (user report) [S], cloud sync. [S]
- Paprika 4 launched Nov 2026: $14.99/yr subscription, 1-week trial, family sharing, new design, cook mode, social-media import, cookbook/magazine/handwritten-card scanning, AI category suggestion (up to 5). Free-tier details conflict (official: Standard free unlimited + sync; TechBytes/Verge: 50 recipes, single pantry) [U]. https://paprikaapp.com/ , https://www.techloy.com/brief/recipe-app-paprika-launches-version-4-with-new-features-1u003r0/
- Badly: free-text ingredients, no official API/MCP, ageing UI (pre-4), lock-in perceptions; export is app-specific.
- Copy: tap an ingredient quantity to rescale the whole recipe from that ingredient; bookmarklet/one-tap clipping; pantry + meal plan in one.

### 2.7 ReciMe
- Well: social import (Instagram, TikTok, Facebook, Pinterest; YouTube disputed) with cleaned ingredient/step output; shareable cookbooks; grocery list by aisle or by recipe; in-app delivery ordering; nutrition per recipe; weekly planner by meal slot. [S: App Store/Play listings] https://apps.apple.com/us/app/recime-recipes-meal-planner/id1593779280
- Badly: grocery list does not merge duplicate ingredients (recurring complaint) [S]; paywall on unlimited web imports/private recipes; no bulk export; scan accuracy "dodgy".
- Copy: social-video import; avoid its list-merge failure.

### 2.8 Mela (iOS/Mac, one-time purchase)
- Well: elegant native UI; import from URL, camera/photo (Apple Vision OCR with quick block categorisation), and YouTube/Instagram/TikTok video descriptions (v2.5); built-in web recipe search; collections; portion scaling; Paprika import; bulk export. [S: MacStories] https://www.macstories.net/reviews/mela-an-elegant-and-innovative-recipe-and-cooking-app-for-iphone-ipad-and-mac/ , https://macstories.net/?p=77748
- Badly: Apple-only; ingredient groups unconfirmed [U]; Mac sold separately.
- Copy: OCR block-labelling UX (tap a block -> "ingredients"/"steps"/"title").

### 2.9 Crouton (Apple-only)
- Well: step-by-step cook mode; auto-detected timers on Lock Screen/Watch/Vision Pro; guided weighing with Bluetooth scales; Combustion probe; single-photo AI import; RSS feeds of recipe sites; tags/folders; iCloud sync; PDF export. [S: App Store/RecipeSage] https://apps.apple.com/app/crouton/id1461650987
- Badly: Apple-only, recipe-count IAP limit, export `.crumb` is app-specific.
- Copy: timer auto-detection with live notifications; scale integration (niche).

### 2.10 Pestle
- Well: iOS/iPad/Watch/Vision; hands-free voice step navigation; unlimited timers; share-sheet clip; camera scan; social import claims in listing; iCloud sync. [S] https://www.macstories.net/reviews/pestle-1-2-the-macstories-review/
- Badly: Mac support limited; Shortcuts/Siri absent at review time [S]; no pantry. 
- Copy: voice step navigation in cook mode.

### 2.11 AnyList
- Well: best-in-class shared list (real-time, store categories reorderable, assign items to specific stores & filter); Siri + Alexa add (Alexa also answers meal-plan questions, shows recipes on Echo Show - but user reports say Alexa/Google support broke or ended; verify) [S/U]; recipe import from thousands of sites; recipe search by name/ingredient/rating/time; meal-plan calendar generating list; Complete tier ($9.99/yr individual, $14.99 household) gates meal plan calendar, scaling, web/Mac [S]. https://www.anylist.com , https://help.anylist.com/articles/getting-started
- Badly: no bulk export, no public API/MCP, recipe features thin; Google Assistant unsupported per a 2025 review [S/U].
- Copy: store-specific lists + per-store category order; voice add; fast sync UX.

### 2.12 Plan to Eat
- Well: planner-first: drag recipes to calendar, **leftovers and frozen-meal tracking**, scale servings per entry, reschedule; shopping list auto-merges and sorts into store-aisle categories (editable per store), can assign items to stores; family sync; imports from many apps. [S/V listing] https://www.plantoeat.com/tour/automated-grocery-list-maker/ , https://apps.apple.com/us/app/plan-to-eat/id1215348056
- Badly: no official API/MCP; dated UI [U]; no AI; export is manual file.
- Copy: leftovers as first-class planner item; merged list with per-store aisle order.

### 2.13 Samsung Food (ex-Whisk)
- Well: free; large recipe corpus; AI personalised recs; Food+ adds health-profile meal plans, plans prioritising items nearing use-by in your Food List, **Vision AI to add pantry items from a photo**; appliance integration (SmartThings ovens); Whisk heritage = ingredient-to-retailer shoppable lists and good serving scaling (Mealie users say they miss it) [S]. https://news.samsung.com/us/upgraded-samsung-food-raises-bar-for-food-experiences-ifa-2024/
- Badly: corporate-ownership risk, no export found [U], no MCP; Alexa support only via Family Hub fridges (not app-level; Whisk-era voice claims are dated [U]).
- Copy: use-by-aware planning; photo -> pantry.

### 2.14 Copy Me That
- Well: very reliable web clipper (extension), free to 40 recipes then ~$1/mo [S: Cooklang blog] ; shopping list + planner; HTML export. 
- Badly: needs internet, dated UI, no API [U]. Site was 503 when fetched [U for feature details].
- Copy: one-click extension that also grabs notes/images.

### 2.15 Umami
- Not researched in depth (no search performed). Background: open-source self-hosted Umami recipe manager... [U] - do not rely. (Do not confuse with Umami Analytics.)

### 2.16 Skylight Calendar (wall display)
- Meal planner and Sidekick need Calendar Plus / Skylight Plus subscription [V]. Up to 4 renameable meal categories per day; meals can hold multiple recipes; "Save to Recipes" toggle; Sidekick builds recipes from URL, photo of a written recipe, voice description, or **photo of your fridge**; email-in import (`<device>@ourskylight.com`) for events, recipes (text/images/zips/URLs), menus (PDF/spreadsheet), photos, with confirmation email and Undo Import; known mis-parses (school menus read as events). [V] https://skylight.zendesk.com/hc/en-us/articles/47278643288091 , https://skylight.zendesk.com/hc/en-us/articles/44739809442587-Using-the-Meal-Planner
- Badly: subscription paywall, no export, grocery/leftover coverage not documented in the pages read [U].
- Copy: **email-in ingestion with undo and confirmation**; wall-display "what's for dinner" view (Meal Plan Vault also ships a kitchen display).

### 2.17 Eat Your Books
- Well: index of ~2.8M recipes across cookbooks/magazines; search by ingredient across the books you own, shows book + page; bookshelf model. Free to search, paid to add books (0/52/unlimited tiers). [S] https://eatyourbooks.com/quick-tour , https://eatyourbooks.com/member-benefits
- Badly: no recipe text (copyright) so cook-from-it is external; no export found [U].
- Copy: "which of my books/saved recipes use X" ingredient search; physical-book pointer (book + page) for recipes the user owns - cheap way to cover cookbooks without copying text.

### 2.18 RecipeSage
- Well: free, source-available (AGPL + non-commercial self-host clause [S]), public documented API, exports PDF/JSON-LD/text, imports from many apps (Copy Me That, Crouton, Mela, Paprika...), shopping lists, meal planner, optional OpenAI scan-from-image/PDF; recent "convert metric/imperial while scaling". [S] https://github.com/julianpoy/RecipeSage , https://docs.recipesage.com/docs/tutorials/faq/
- Badly: dated UI [U]; licence ambiguity.
- Copy: **JSON-LD (schema.org) export** as the portable default; documented per-app import guides.

### 2.19 Mealime (closed)
- Shut down Oct 21, 2026; accounts and data deleted; recipes move to Albertsons "Meals Hub" [V] https://www.mealime.com/closing . Lesson: export/data portability is a trust feature; Cooklang cites Yummly (2024) and Evernote Food (2015) closures too [S].
- Was known for simple, family-sized, aisle-sorted lists and grocery-delivery hand-off [S].

### 2.20 Eat This Much
- Well: auto-generated daily/weekly plans from calories/macros, diet, exclusions, budget, schedule; pantry tools; own foods/recipes; barcode; food logging [S: own blog, promotional]. https://blog.eatthismuch.com/best-mealime-alternatives/
- Badly: single-person macro model (hard for families), setup effort, free tier limited, pricing figures conflict across sources; leftovers/API not verified [U].
- Copy: constraint solver (macro/budget/exclusions) as a deterministic layer under the LLM.

### 2.21 AI-first newcomers 2025-26
- Meal Plan Vault, Ration, Cuoco, Deglaze, CoPantry: MCP-native (see 1.2). Meal Plan Vault stands out: household voting on meals, meal-prep batches with use-by, sale-aware planning, kitchen display, ZIP export, free MCP tier. [V for MPV; S for others]
- AI Menu4You (Oct 2026, dietitian-authored 2,800 recipes, per-member plans, Instacart) [S: press release]; FridgeSpy (pantry-first, public Jun 2026) [S: press release]; Fond, Recipy (self-published guides, marketing) [S]. Flavorish (backup/restore blog) [U].
- Common pattern: LLM generates recipes/plans, but the winners expose state (pantry, plan, list) through tools so any assistant can act on it.

## 3. Comparison table (Y = yes, P = partial, N = no, ? = unverified)

| App | Self-host/OSS | Structured ingr. | Ingr. groups | Step-ingr. link | URL import | Social video | Photo/OCR/PDF | AI | Scaling | Meal plan | Leftovers | Pantry | "What can I cook" | Aisle sort | Voice | Households | Cook mode | Offline | Bulk export | API | MCP |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Tandoor | Y | Y | Y (step) | Y | Y | ? | ? | Y (text) | Y | Y | P | P | ? | Y | N | Y | P | PWA | P | Y | community |
| Mealie | Y | Y | Y | P | Y | Y (AI) | Y (AI) | Y | Y | Y | P (note) | N | N | P (labels) | N | Y | Y | list | Y | Y | community |
| KitchenOwl | Y | P | ? | N | ? | N | N | ? | ? | P | ? | N | N | Y | N | Y | ? | P | JSON | Y | N |
| Grocy | Y | Y | ? | N | add-on | N | N | N | Y | P | N | Y | Y (fulfillment) | ? | N | P | N | PWA | P | Y | N |
| Cooklang | Y | Y | Y | Y | CLI/Cookify | N | N | N | Y | P (.menu) | N | Y (pantry.conf) | N | Y (aisle.conf) | N | N | Y (app) | Y | files | CLI | N |
| Paprika | N | N | ? | N | Y | Y (v4) | Y (v4) | P | Y (+1-ingr) | Y | ? | Y | N | Y | N | P (v4 family) | Y | Y | Y | unofficial | community |
| ReciMe | N | ? | ? | ? | Y | Y | Y | ? | ? | Y | ? | ? | ? | Y | N | P | ? | ? | PDF only | N | N |
| Mela | N | ? | ? | N | Y | Y | Y | N | Y | N? | N | N | N | Y | N | N | Y | Y | Y | N | N |
| Crouton | N | ? | ? | N | Y | ? | Y (AI) | Y | Y | Y | N | N | N | Y | N | P | Y | Y | Y | N | N |
| Pestle | N | ? | ? | N | Y | Y | Y | P | ? | N | N | N | N | Y | Y (steps) | N | Y | Y | ? | N | N |
| AnyList | N | P | ? | N | Y | N | N | N | Y (paid) | Y | N | N | N | Y (per store) | Siri/Alexa | Y | N | Y | N | unofficial | N |
| Plan to Eat | N | P | ? | N | Y | N | N | N | Y | Y | Y | N | N | Y | N | Y | N | P | Y | N | community |
| Samsung Food | N | ? | ? | ? | Y | ? | ? | Y | Y | Y | N | Y (photo) | P | Y | fridge | Y | Y | ? | ? | N | N |
| Copy Me That | N | N | ? | N | Y | N | N | N | Y | Y | N | N | N | Y | N | P | N | N | HTML | N | N |
| Skylight | N | ? | ? | ? | Y | ? | Y | Y | ? | Y | ? | N | fridge photo | ? | voice (Sidekick) | Y | ? | n/a | N | N | N |
| Eat Your Books | N | Y (indexed) | N | N | Y | N | N | N | N | N | N | N | search by ingr. | N | N | N | N | N | ? | N | N |
| RecipeSage | Y* | P | ? | N | Y | N | Y | Y (opt) | Y | Y | N | N | N | Y | N | Y | N | PWA | Y | Y | N |
| Eat This Much | N | Y | N | N | ? | N | N | Y (solver) | Y | Y | ? | Y | N | Y | N | P | N | N | ? | ? | N |
| Meal Plan Vault | N | ? | ? | ? | Y | ? | Y (premium) | Y | ? | Y | Y (prep) | Y | Y | Y | N | Y | ? | ? | ZIP | via MCP | Y (official) |

Cells marked ? were not verified; "Y" for apps without a cited source above comes from background knowledge and should be re-checked before relying on it.

## 4. Ideas to steal (ranked)

1. **Structured ingredient model + step-ingredient linking** (Tandoor, Cooklang, Mealie): ingredients as {qty, unit, food, note, group}; each step lists which ingredients/quantities it uses, enabling cook mode with ingredients beside the step and correct scaling.
2. **Import everything with undo and review** (Mealie AI import incl. video audio, Mela OCR block labelling, Skylight email-in with Undo Import): URL JSON-LD first, LLM fallback, social video via transcript, photo/PDF; always show a diff/review screen.
3. **Merged, aisle-sorted shopping list with per-store category order** (Plan to Eat, AnyList, Tandoor, Cooklang aisle.conf) - and fix ReciMe's complaint of non-merged duplicates.
4. **Pantry as data + recipe fulfillment** (Grocy, Cooklang pantry.conf, Samsung Food use-by prioritisation, MPV `find_recipes_with_ingredients`): "can cook / missing 2 items" and expiry-aware planning.
5. **MCP server done well** (MPV, Ration, Mealie community): ~30-40 curated tools, propose->commit planning, `confirm` on destructive tools, pantry as resource, prompts ("what can I make tonight"), OAuth for hosted.
6. **Leftovers and batch cooking as first-class planner entries** (Plan to Eat, MPV meal prep with use-by, Mealie notes).
7. **Planner rules/constraints**: Mealie random-pick filters, Eat This Much macros/budget/exclusions, household diets/allergies flag, ratings and "last made" history to avoid repeats.
8. **Portable data**: JSON-LD/schema.org + Cooklang + zip export; documented import guides per app (RecipeSage). Mealime's deletion shows why this builds trust.
9. **Scale-by-one-ingredient and honest conversion** (Paprika, RecipeSage): non-linear flags (salt/leaven), density-backed volume<->weight, show both units side by side (Mealie survey asks).
10. **Timers auto-detected from steps + voice step navigation** (Crouton, Pestle).
11. **Households**: group > household split (Mealie), roles (Tandoor, MPV), meal voting (MPV).
12. **Wall/kitchen display and iCal feed** (Skylight, MPV, Mealie, Tandoor).
13. **Notifier/webhook events** (Mealie Apprise) for automation (Home Assistant).
14. **Physical-cookbook index pointer** (Eat Your Books): book + page references.

## 5. Features users love / beg for that are NOT in the planned list (candidates)

Planned list excluded: multi-source import, AI planner w/ ratings+leftovers, MCP, voice-assistant list, pantry w/ photo+substitutions, AI cookbook organisation, collaboration, food photos, structured editor w/ groups, smart scaling/unit conversion, volume->weight, scale-by-one-ingredient.

1. Cook-log / "last made" history with notes per cook (Mealie MCP has `mark_recipe_last_made`) and per-cook modifications that can be promoted into the recipe.
2. Auto-detected step timers with lock-screen/watch notifications (Crouton) and hands-free voice step navigation (Pestle).
3. Shopping list merge/dedupe across recipes with unit math (ReciMe's top complaint) and "I already have it" pantry subtraction.
4. Per-store lists and category orders; price/sale-aware planning and cart hand-off (MPV, AnyList, Instacart).
5. Nutrition per serving and per-day targets (ReciMe, Tandoor, Eat This Much).
6. Offline-first PWA with background sync; real-time shared list (KitchenOwl).
7. Email-in / share-sheet / browser-extension capture with undo (Skylight, Copy Me That, Mela).
8. Calendar sync: iCal feed and optionally two-way (Mealie, Tandoor); wall-display view.
9. Non-linear scaling warnings and cookware/pan-size scaling (e.g., 9" -> 12" pan) [U as feature request; scaling gaps seen in GNOME/Mealie threads].
10. Meal-prep/batch cooking with fridge/freezer use-by tracking (MPV, Plan to Eat freezer).
11. Household voting / meal requests; per-member diets and allergen flags.
12. Menus / events: holiday menu with countdown schedule and consolidated grocery list (MPV `plan_holiday_menu`); "menu" as recipe-of-recipes (Cooklang .menu).
13. Hardware integration: Bluetooth scale guided weighing, probe thermometers (Crouton), oven control (Samsung).
14. Recipe sources/RSS follow feed (Crouton, MPV recipe-site feeds) and web recipe search inside the app (Mela).
15. Webhooks/notifier events and automation hooks (Mealie, Home Assistant integrations in Mealie/KitchenOwl).
16. Printable cookbook / PDF export with layout (MPV, Crouton).
17. Recipe-in-recipe (sub-recipes, e.g. "pie crust") with scaled quantities flowing into the parent shopping list (Cooklang, Tandoor) [Tandoor sub-recipe: U].

## 6. Not verified / gaps
- Umami (recipe app): not researched.
- Grocy feature list beyond the API/fulfillment items; KitchenOwl URL import; Copy Me That current feature set (site 503) and second export option; Plan to Eat export file format; Samsung Food export; ReciMe/Skylight collaboration details; Mela/Crouton ingredient groups; Eat This Much API and leftovers; Paprika free-tier conflict and official export menu path; AnyList Alexa/Google current status; `.paprikarecipes` and `.melarecipe` exact encoding (inspect real exports).
- Several 2026 "AI-first" apps appear only in vendor/press-release sources.
