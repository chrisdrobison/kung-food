# Decisions

One row per decision record, in number order. To add one: write `NNNN-title.md` here, then add its row (number linked to the file, title in about twelve words, area, status).
A test fails when a file has no row or a row has no file.

| No. | Title | Area | Status |
|---|---|---|---|
| [0001](0001-wolverine-for-messaging.md) | Wolverine for command dispatch and background jobs | messaging | accepted |
| [0002](0002-managed-image-processing.md) | Meziantou.Framework.Imaging for image processing | images | accepted |
| [0003](0003-vue-frontend.md) | Vue for the frontend | web app | accepted |
| [0004](0004-ports-and-adapters-layout.md) | Ports in their own library, one library per data source | layout | accepted |
| [0005](0005-controllers-openapi-scalar.md) | Controllers, OpenAPI and Scalar for the HTTP API | HTTP API | accepted |
| [0006](0006-identity-stays-in-the-transport.md) | ASP.NET Core Identity stays in the transport | auth | accepted |
| [0007](0007-household-scoping.md) | Household scoping carried by message and port, checked by tests | households | accepted |
| [0008](0008-s3-emulator-and-blob-keys.md) | floci as the S3 emulator, and keys the store composes | blob store | accepted |
| [0009](0009-generated-api-client.md) | Generate the web API client with Hey API | web app | accepted |
| [0011](0011-pwa-shell.md) | PWA shell with a prompted update and no runtime caching | web shell | accepted |
| [0012](0012-dark-theme-keeps-the-light-type.md) | The dark theme keeps the light theme's type | web shell | accepted; its heading font is superseded by [0169](0169-green-bars-new-type-and-two-greens.md) |
| [0013](0013-row-level-security.md) | Postgres row-level security behind household scoping | households | superseded by [0065](0065-household-scoping-without-row-level-security.md) |
| [0014](0014-invitations.md) | Invitations: single-use hashed tokens | households | accepted |
| [0015](0015-google-sign-in.md) | Google sign-in by OpenID Connect, linked by subject | auth | accepted |
| [0016](0016-aspire-testing-starts-the-system.md) | Integration and acceptance tests start the AppHost | build | accepted |
| [0017](0017-recipe-versions-as-snapshots.md) | A recipe keeps one full snapshot per save | recipes | accepted |
| [0018](0018-sortablejs-for-drag.md) | SortableJS for dragging in the recipe editor | recipes | accepted |
| [0019](0019-step-ingredient-links.md) | Step ingredient links are spans beside plain text | recipes | accepted |
| [0020](0020-guarded-page-fetch.md) | Pages are fetched only through guards | import | accepted; its reading of robots.txt is superseded by [0162](0162-an-import-ignores-robots-txt.md), its test-only loopback option is superseded by [0148](0148-loopback-for-tests-is-not-a-setting.md) |
| [0021](0021-recipe-page-reader.md) | AngleSharp and a JSON-LD walker read a recipe page | import | accepted |
| [0022](0022-import-draft.md) | An import keeps a draft computed from its snapshot | import | accepted |
| [0023](0023-model-gateway.md) | One model gateway, many providers, a monthly cap | models | accepted |
| [0024](0024-saving-an-import-with-provenance.md) | Saving an import makes a recipe with provenance | import | accepted |
| [0025](0025-model-fallback-for-imports.md) | An import may ask a model for gaps; the member confirms | import | accepted |
| [0026](0026-undoing-an-import.md) | Undoing an import removes the recipe and the page | import | superseded by [0029](0029-deleting-a-recipe.md) |
| [0027](0027-importing-pasted-text.md) | Pasted text is an import read by a deterministic reader | import | accepted; its undo is superseded by [0029](0029-deleting-a-recipe.md) |
| [0028](0028-duplicate-imports.md) | An import is checked against the library for duplicates | import | accepted |
| [0029](0029-deleting-a-recipe.md) | Any recipe can be deleted, imported ones too | recipes | accepted |
| [0030](0030-importing-an-uploaded-file.md) | An uploaded PDF or Word file is read as its text | import | accepted |
| [0031](0031-reading-scans-and-photos-with-a-model.md) | Scans and photos are read by a vision model, confirmed | import | accepted |
| [0032](0032-several-recipes-in-one-document.md) | A document of several recipes is split by code | import | accepted |
| [0033](0033-recipe-photos.md) | A recipe has one photo, sized in the background | photos | partly superseded by [0036](0036-photo-saved-with-the-recipe.md) |
| [0034](0034-the-photo-of-an-imported-recipe.md) | An imported page's photo is copied once, never hot-linked | photos | accepted |
| [0035](0035-yield-times-and-notes.md) | Yield, times and notes are recipe content | recipes | accepted |
| [0036](0036-photo-saved-with-the-recipe.md) | The editor sends a photo change with Save | photos | accepted |
| [0037](0037-recipe-search.md) | Recipe search with Postgres full-text and trigrams | search | accepted |
| [0038](0038-recipe-tags.md) | Tags on a recipe | recipes | accepted |
| [0039](0039-cook-mode.md) | Cook mode is a full-screen route, one step at a time | cook mode | accepted |
| [0040](0040-cook-mode-timers.md) | Cook mode timers found by code, run on the wall clock | cook mode | accepted |
| [0041](0041-cookbooks.md) | Cookbooks | cookbooks | accepted |
| [0042](0042-export.md) | Export as schema.org JSON-LD and a streamed zip | export | accepted |
| [0043](0043-bringing-an-archive-back-in.md) | An archive is restored by a background job | export | accepted |
| [0044](0044-food-catalogue.md) | Food catalogue matched to ingredient lines by code | foods | accepted |
| [0045](0045-cook-log.md) | Cook log | cook log | accepted |
| [0046](0046-food-weights.md) | Food weights from USDA data | foods | partly superseded by [0047](0047-weight-view.md) |
| [0047](0047-weight-view.md) | The weight view scales the API's estimate in the browser | foods | accepted |
| [0048](0048-shopping-list.md) | Shopping list | shopping | accepted |
| [0049](0049-live-shopping-list.md) | The shopping list is live: a notice, then a re-read | shopping | accepted |
| [0050](0050-offline-shopping-list.md) | The shopping list works offline with a queue | shopping | accepted |
| [0051](0051-week-plan-by-hand.md) | Week plan by hand | planning | accepted |
| [0052](0052-shopping-list-from-a-week.md) | Shopping list from a week | planning | accepted |
| [0053](0053-leftovers-in-the-week-plan.md) | Leftovers in the week plan | planning | accepted |
| [0054](0054-how-did-it-go.md) | How did it go? | planning | accepted |
| [0055](0055-suggest-meals-by-code.md) | Suggest meals by code | planning | accepted |
| [0056](0056-one-cake-build.md) | One Cake build for CI and local runs | build | accepted |
| [0057](0057-foods-an-eater-does-not-eat.md) | Foods an eater does not eat | eaters | accepted |
| [0058](0058-eaters-in-the-web-app.md) | Eaters in the web app | eaters | accepted |
| [0059](0059-food-warnings-on-the-week-plan.md) | Food warnings on the week plan | planning | accepted |
| [0060](0060-calendar-feed.md) | Calendar feed | planning | accepted |
| [0061](0061-mcp-server-with-access-tokens.md) | MCP server with access tokens | MCP | accepted |
| [0062](0062-mcp-shopping-list-changes.md) | MCP shopping list changes | MCP | accepted |
| [0063](0063-mcp-week-plan-tools.md) | MCP week plan tools | MCP | accepted |
| [0064](0064-mcp-save-recipe.md) | MCP `save_recipe`: an assistant makes or changes a recipe | MCP | accepted |
| [0065](0065-household-scoping-without-row-level-security.md) | Households kept apart by query filters, a write check and tests, without row-level security | households | accepted |
| [0066](0066-pre-generated-handler-code-in-production.md) | Production starts from pre-generated Wolverine handler code | platform | accepted |
| [0067](0067-paprika-export-file.md) | A Paprika export file is read by code, and each chosen recipe is an import | import | accepted |
| [0068](0068-choosing-a-household.md) | The household an account works in is chosen on the device | households | accepted |
| [0069](0069-cook-log-in-the-archive.md) | The archive carries the cook log and restore brings it back | export | accepted |
| [0070](0070-mcp-log-cook.md) | MCP `log_cook`: an assistant logs that a recipe was cooked | MCP | accepted |
| [0071](0071-mcp-cookbook-tools.md) | MCP cookbook tools: `list_cookbooks`, `get_cookbook` and a cookbook filter on `search_recipes` | MCP | accepted |
| [0072](0072-renaming-and-merging-tags.md) | Renaming and merging tags | recipes | accepted |
| [0073](0073-access-token-expiry.md) | Access tokens can expire | MCP | accepted |
| [0074](0074-unlinking-google.md) | A Google sign-in can be unlinked, and an account always keeps one way in | auth | accepted |
| [0075](0075-model-usage-on-the-account-page.md) | A household's model usage is on the account page | models | accepted |
| [0076](0076-the-week-solver.md) | The week solver: night rules, a plan check and a search over the whole week, in the Domain | planning | accepted |
| [0077](0077-preferences-for-the-week.md) | Preferences for the week: wishes the solver keeps by points, and the answer says which are met | planning | accepted |
| [0078](0078-wishes-for-the-week.md) | Wishes for the week: a model reads the words, code guards the answer, the member accepts | planning | accepted |
| [0079](0079-pantry-by-hand.md) | The pantry by hand: locations, stock as have, low or out, live like the shopping list | pantry | accepted |
| [0080](0080-oauth-authorization-server.md) | The app is its own OAuth authorization server, with OpenIddict, for clients known by a metadata document | MCP | accepted |
| [0081](0081-checked-items-to-the-pantry.md) | Checked shopping items to the pantry: the member chooses, one command, the list is left alone | pantry, shopping | accepted |
| [0082](0082-pantry-from-a-photo.md) | Pantry from a photo: a model names what it can see, code matches it, the member confirms | pantry | accepted |
| [0083](0083-pantry-first-suggestions.md) | Pantry first: Suggest meals can prefer recipes with little to buy, by night points that never outweigh a wish | planning, pantry | accepted |
| [0084](0084-control-sizes-follow-the-pointer.md) | A denser look: control sizes follow the pointer, and both themes are green | web app | accepted; its sizes, colours and heading font are superseded by [0169](0169-green-bars-new-type-and-two-greens.md) |
| [0085](0085-side-bar-leads-to-cookbooks-and-tags.md) | The side bar leads to cookbooks and tags, and recipes are a photo grid | web app, recipes | accepted; its side bar Tags group is superseded by [0169](0169-green-bars-new-type-and-two-greens.md) |
| [0086](0086-ingredients-first-and-one-line-editor.md) | The recipe page puts the ingredients first, and the editor is one line for each thing | web app, recipes | accepted |
| [0087](0087-shopping-and-pantry-in-one-line-rows.md) | Shopping and pantry are lists of one-line rows, and a stocked food can be moved | web app, shopping, pantry | accepted |
| [0088](0088-the-week-at-a-glance.md) | The week plan shows the week at a glance: seven columns, photo and time on each meal | web app, planning | accepted |
| [0089](0089-account-and-import-in-rows.md) | The account page and import are lines and rows, not boxes; the made token stays on the page | web app, account, import | accepted |
| [0090](0090-pantry-fit-on-recipes.md) | Pantry fit on recipes: each line is on hand, to buy, a staple or unknown, and "What can I make" orders the list by fewest things to buy | pantry, recipes, planning | accepted |
| [0091](0091-use-by-dates.md) | Use-by dates: a stock may carry one, and the planner prefers meals that use food in time, by week points that never outweigh a wish | pantry, planning, web app | accepted |
| [0092](0092-curated-substitutes.md) | Curated substitutes: a hand-written table says what in the pantry can stand in for a food to buy | pantry, recipes, web app | accepted |
| [0093](0093-recipes-by-food-due-soon.md) | Recipes by food due soon: "What can I make" can order by the soonest use-by date, and each recipe says which of its foods is due | pantry, recipes, web app | accepted |
| [0094](0094-sharing-a-cookbook-with-a-household.md) | Sharing a cookbook with a household: a single-use link gives another household a read-only view of it | cookbooks, households, web app | accepted |
| [0095](0095-editing-a-shared-cookbook.md) | Editing a shared cookbook: a share has a role, and a household that may edit changes the one recipe the other household has | cookbooks, recipes, households, web app | accepted |
| [0096](0096-saving-a-copy-of-a-shared-recipe.md) | Saving a copy of a shared recipe: the copy is a new recipe of the household, with the other household's name and a link to the original | cookbooks, recipes, households, photos, export, web app | accepted |
| [0097](0097-a-public-page-for-a-cookbook.md) | A public page for a cookbook: a link in the path opens a server-rendered page that needs no account and no script | cookbooks, recipes, export, photos, web app | accepted |
| [0098](0098-comments-on-a-shared-recipe.md) | Comments on a shared recipe: a comment belongs to a recipe in one cookbook, and a third role may write it | cookbooks, recipes, households, web app | accepted |
| [0099](0099-activity-of-a-shared-cookbook.md) | Activity of a shared cookbook: read from what is already kept, and what is new is counted for each person | cookbooks, recipes, households, web app | accepted |
| [0100](0100-importing-the-page-open-in-the-browser.md) | Importing the page open in the browser: a bookmark hands it over in a tab we own, and the member presses Import | import, web app | accepted |
| [0101](0101-sections-in-a-cookbook.md) | Sections in a cookbook: each recipe is in one section or none, and the cookbook's one order stays a flat list | cookbooks, recipes, export, web app | accepted |
| [0102](0102-suggested-sections.md) | Suggested sections: a model sorts the recipes in no section, code guards the answer, the member accepts | cookbooks, models, web app | accepted |
| [0103](0103-likely-duplicates-in-a-cookbook.md) | Likely duplicates in a cookbook: code compares the recipes, the member removes the extra ones | cookbooks, imports, web app | accepted |
| [0104](0104-what-is-left-after-cooking.md) | What is left after cooking: code works out the pantry's change, the member confirms it, one call can undo it | pantry, cook log, kitchen, web app | accepted |
| [0105](0105-suggested-tags.md) | Suggested tags: a model suggests tags for a cookbook's recipes, code guards the answer, the member accepts | cookbooks, recipes, models, web app | accepted |
| [0106](0106-scale-from-an-ingredient.md) | Scale from an ingredient: the factor is what you have over the line's amount, exact, with a rounding to a sensible multiplier offered | kitchen, recipes, web app | accepted |
| [0107](0107-container-images.md) | Container images: the SDK builds the API and migrator images, tagged by date and run number, pushed to GitHub by hand | build | accepted |
| [0108](0108-leave-the-pantry-off-a-weeks-list.md) | Leave the pantry off a week's list: the server leaves out the lines the pantry covers with the recipe line rule, and names the foods it left out | planning, pantry, shopping, web app | accepted |
| [0109](0109-data-protection-keys-in-postgres.md) | Data protection keys in Postgres: sealed with a secret of their own, so cookies and tickets survive a redeploy | auth | accepted |
| [0110](0110-similar-foods.md) | Similar foods: hand-written groups let a to-buy line name a like food the pantry has | pantry, recipes, web app | accepted |
| [0111](0111-documentation-site.md) | Documentation site: Docusaurus in doc/site, its own copy for outsiders, Firebase Hosting with PR previews | docs, build | accepted |
| [0112](0112-ci-runs-what-a-pull-request-can-affect.md) | CI runs only the jobs a pull request can affect; a push to main runs them all | build | accepted |
| [0113](0113-a-models-substitute-suggestion.md) | A model's substitute suggestion: asked once when the member presses a button, for the to-buy lines only, answered by line and guarded by code, kept only while the page is open | pantry, recipes, models, web app | accepted |
| [0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md) | The documentation site publishes only the screenshots its pages name, copied at build | docs, build | accepted; its static folder is superseded by [0146](0146-docs-site-screenshots-are-webp-built-into-the-pages.md) |
| [0115](0115-an-ingredient-line-links-to-a-recipe.md) | An ingredient line links to a recipe: the link is stored on the line, loops are refused at save, deleting the recipe unlinks, restoring drops what no longer holds | recipes, cookbooks, web app | accepted |
| [0116](0116-food-warnings-carry-no-safety-caveat.md) | Food warnings carry no safety caveat, and householdAvoidsFoods is gone | recipes, planning, MCP, web app | accepted |
| [0117](0117-configuration-reference-generated-from-settings-classes.md) | The configuration reference is generated from settings classes, which hold every key the API and migrator read | docs, build, auth | accepted |
| [0118](0118-a-compose-file-checked-on-every-change.md) | A compose file for self-hosters, with versitygw, started and checked on every change | deploy, build, docs | accepted |
| [0119](0119-sign-in-with-a-password.md) | A password is a third way in, hashed in the transport and locked for 15 minutes after five wrong ones | auth | accepted |
| [0120](0120-password-reset-by-emailed-link.md) | A forgotten password is reset by an emailed link, sent over SMTP with MailKit, and Mailpit catches mail in development | auth, build | accepted |
| [0121](0121-api-reference-serves-scalar-and-the-document-itself.md) | The API reference serves Scalar's bundle and the OpenAPI document from the site, not a CDN or the page's script | docs | accepted; serving the bundle is superseded by [0147](0147-api-reference-loads-scalar-from-jsdelivr.md) |
| [0122](0122-a-linked-recipe-scales-with-its-line.md) | A linked recipe scales with its line: the factor is exact, in the Kitchen engine, and the browser multiplies it | recipes, kitchen | accepted |
| [0123](0123-a-linked-recipes-ingredients-go-on-the-shopping-list.md) | A linked recipe's ingredients go on the shopping list, multiplied exactly, as the outer recipe's share | shopping, recipes | accepted |
| [0124](0124-sharing-to-the-installed-app.md) | The installed app is a share target: a GET to the import page that fills it in, and the press is the consent | import, webapp | accepted |
| [0125](0125-google-drive-import.md) | A Google Drive file is read by the server with the member's own `drive.file` token, then imported as an uploaded file | import, auth | accepted |
| [0126](0126-mcp-import-recipe.md) | `import_recipe`: an assistant sends a page or text to the app's import and the member reviews the draft in the app | mcp, import | accepted |
| [0127](0127-mcp-planning-context.md) | `get_planning_context`: one read-only answer with the eaters, recent verdicts, pantry, tags and open days an assistant plans a week with | mcp, planning | accepted |
| [0128](0128-crop-and-rotate-in-the-browser.md) | Take, crop and rotate a photo in the browser on a canvas and send the JPEG, with no server change | photos, import, web app | accepted |
| [0129](0129-scale-modes-discrete-and-sublinear.md) | Scale modes: seasoning says taste and adjust, eggs and other things you cannot split scale to whole numbers | kitchen, recipes, foods, web app | accepted |
| [0130](0130-household-food-weights.md) | A household corrects the weight of a food (a cup of flour is 120 g here), it replaces USDA's in all its recipes and shows with no `~` | kitchen, foods, recipes, web app | accepted |
| [0131](0131-fixed-and-to-taste-scale-modes.md) | A line's note sets its scale mode: butter for greasing is fixed (not scaled), parsley for garnish is to taste | kitchen, recipes, web app | accepted |
| [0132](0132-count-bridge.md) | Scale from a weight for a line written as a count or in cups: the line's weight on file is used, else the dialog asks what one weighs | kitchen, recipes, web app | accepted |
| [0133](0133-pan-size.md) | Pan size: scale a recipe by the area of the pan you have over the recipe's, exact with π as 355/113, the pan read from the steps in the browser | kitchen, recipes, web app | accepted |
| [0134](0134-instance-admin.md) | Instance admin: a table of its own, the first account becomes one under an advisory lock, `Admin:FirstAdminEmail`, `grant-admin` through database access, 404 for everyone else | households, auth, web app | accepted |
| [0135](0135-household-owners.md) | A household has several owners: an owner makes a member an owner and steps only themselves down, never another owner; the last owner cannot step down, held by locking the member rows | households, web app | accepted |
| [0136](0136-signing-in-again.md) | Signing in again: the sign-in time in the cookie ticket's properties, recent is 5 minutes, unknown is not recent, the decision in the interactor, the ordinary sign-in endpoints, Google's account chooser with a hint | auth, admin, web app | accepted |
| [0137](0137-storage-ledger.md) | Storage ledger: every blob a household stores is a row with its size, `HouseholdFiles` is the only interactor that reaches the blob store, a backfill and a daily reconcile that deletes nothing | storage, instance admin, web app | accepted |
| [0138](0138-session-checked-every-request.md) | The cookie session is re-validated against the account on every request with one primary-key read, instead of a security stamp checked every few minutes, so a disabled account's sessions end at once | auth, admin | accepted |
| [0139](0139-google-cloud-storage-blob-store.md) | Google Cloud Storage as a second blob store: a native adapter with Application Default Credentials, one key scheme shared in `KungFood.DataSources.Blobs`, checked against fake-gcs-server | storage, deploy | accepted |
| [0140](0140-invitation-links-in-the-web-app.md) | Invitation links in the web app: a public join page, the token moved from the fragment to `sessionStorage` so no request line or log carries it, no household preview before joining, withdraw without confirmation | households, web app | accepted |
| [0141](0141-sign-up-mode.md) | Sign-up mode: a single-row `ServerSettings` table, one check where an account is created, an invited account joins the household, the token carried through a Google form post | auth, admin, households, web app | accepted |
| [0142](0142-barcode-scan-into-the-pantry.md) | Barcode scan into the pantry: the browser reads the number (`BarcodeDetector` or a zxing-wasm ponyfill the app serves), the household's memory first and Open Food Facts second, a food proposed and the member confirms, the barcode remembered with the stock | pantry, web app | accepted |
| [0143](0143-receipt-photo-into-the-pantry.md) | Receipt photo into the pantry: one vision call reads the food lines and expands the shop's abbreviations, the shelf photo's answer, guards and sheet reused, a new capability `ReadReceipt`, the member confirms | pantry, models, web app | accepted |
| [0144](0144-sign-up-invites.md) | Sign-up invites: a `SignUpInvites` table, the one token field carries them, a third `FirstHousehold` case claims one in the account's transaction, an invite bound to an email refuses another with `invitation-for-another-email`, an anonymous check, an optional emailed link | auth, admin, web app | accepted |
| [0145](0145-admin-households-and-model-budgets.md) | Admin households and model budgets: one `ModelBudgets` service answers which budget a household has (own, saved default, configured), read on every call; the households list is one named `IgnoreQueryFilters` read; `Households.CreatedAt` | admin, models, web app | accepted |
| [0146](0146-docs-site-screenshots-are-webp-built-into-the-pages.md) | The documentation site's screenshots are lossless WebP converted by the copy script, named `@site/screenshots/...webp` so Docusaurus emits each once, hashed, instead of a static folder | docs, build | accepted |
| [0147](0147-api-reference-loads-scalar-from-jsdelivr.md) | The API reference loads Scalar's bundle from jsDelivr at a version pinned in `docusaurus.config.ts`, so builds no longer carry its 4.9 MB | docs | accepted |
| [0148](0148-loopback-for-tests-is-not-a-setting.md) | Loopback for tests is an internal registration and test-only environment variables, not documented settings | import, build | accepted |
| [0149](0149-image-port-takes-bytes-and-decodes-once.md) | The image port takes the caller's bytes and makes every variant from one decode; blob reads allocate only their exact-length result (`PooledDownload` where the length is not sent first); serving an image stays a `byte[]` | images, photos, storage | accepted |
| [0150](0150-storage-quotas.md) | Storage quotas: `StorageQuotas` answers own, saved default or configured quota on every ask, 0 is no limit in storage and configuration, a single upload is refused at the quota and an archive when larger than what is left with a 409 `storage-quota-reached`, only a member's photo, file and archive are refused, a web page's photo is dropped with `StorageFull` | admin, storage, web app | accepted |
| [0151](0151-printing-a-cookbook.md) | Printing a cookbook: a server-rendered print page at `/api/households/{h}/cookbooks/{c}/print` opened in a new tab, a title page, contents and a page per recipe, the browser's print dialog makes the paper or PDF, one inline stylesheet and one script allowed by hash | cookbooks, print | accepted |
| [0152](0152-deleting-a-household.md) | Deleting a household: a durable job removes the blobs, then the rows and the Activity entry in one transaction, ledger rows go with the household row, asking again restarts a job that gave up, OAuth grants end with it, and `POST /api/households` starts an empty household for an account with none | admin, households, storage | accepted |
| [0153](0153-nutrition-per-serving.md) | Nutrition per serving: eight USDA nutrients per 100 g on the foods (`food-nutrients.json`, made by the food-weights script), worked out exactly in Kitchen from each line's stated or estimated weight, per serving or for the whole recipe, a partial mark when a counted food lacks a value, label rounding only when shown, `RecipeDetail.nutrition`, a Nutrition tab on the recipe page | nutrition, foods, recipes, kitchen | accepted |
| [0154](0154-reference-data-in-one-folder.md) | Reference data in one folder, `src/KungFood.Domain/Data/`, with a README; the USDA download declared in `downloads.json` and fetched by the `Download-Data` and `Generate-FoodData` build targets | data, build | accepted |
| [0155](0155-server-wide-model-ceiling.md) | Server-wide model ceiling: one nullable setting with no configuration key, the budget's amount range and `budget-invalid`, checked in `ModelCaller` after the household's budget, a server total read only when a ceiling is saved, a 429 `model-ceiling-reached`, one racing call may overshoot | admin, models | accepted |
| [0156](0156-menus-with-a-timeline.md) | Menus with a timeline: a menu is a name, a day, a serving time to the minute with no zone and up to 30 dishes (recipe once, exact scale, title copied), pure `MenuRules` and `MenuTimeline` (start at serving minus the shown time, start cooking at its cook time, untimed, serve), worked out on every read, up to 100 menus per household, `HH:mm` on the wire | menus, planning, web app | accepted |
| [0157](0157-deleting-an-account.md) | Deleting an account: one `DeleteAccount` command for the person and the admin, refusals checked in order before any write, each household settled in the same transaction (only member: suspended and deleted by the job; only owner: the member who joined earliest, by `HouseholdMembers.JoinedAt`, becomes owner), OAuth grants ended, what it made kept and read as "A former member", the job carries the actor's email | admin, accounts, households | accepted |
| [0158](0158-an-owner-deletes-their-household.md) | An owner deletes their household: one `DeleteOwnHousehold` command refusing in order (`sign-in-again`, `owner-only`, `household-name-mismatch`), one transaction that marks it suspended and deleting and writes a notice for each other member, the admin's job unchanged with the owner as actor, deleting households left out of the household list, notices dismissed from the shell | households, accounts, admin | accepted |
| [0159](0159-floci-gcp-as-the-cloud-storage-emulator.md) | floci-gcp replaces fake-gcs-server as the Cloud Storage emulator: a bucket made by an init script, and no timestamp parsing of our own | storage, dev | accepted |
| [0160](0160-one-scale-and-units-row.md) | One row for servings, units and scale on the recipe page: a stepper and two menus, the factor with Reset when scaled, no yield in the facts when the stepper shows it, units start as last chosen on the device | recipes, web | accepted |
| [0161](0161-serilog-for-console-and-otlp-logs.md) | Serilog writes the console and OTLP logs of the API and the migrator: one line for each request when it ends, passing health probes at Debug, levels from the `Serilog` section in place of `Logging` | platform | accepted |
| [0162](0162-an-import-ignores-robots-txt.md) | An import ignores robots.txt, and a page that shows almost nothing gives its long description as its text | import | accepted |
| [0163](0163-toasts-for-what-an-action-led-to.md) | What an action led to is a toast that fades, worked or failed, in dialogs too; what could not be loaded, warnings, instructions and reports stay on the page as alerts, and a field's error stays at its field | web | accepted |
| [0164](0164-youtube-videos-are-read-with-yt-dlp.md) | A YouTube video is read with yt-dlp when the program is on the PATH: description, captions and picture, else the page | import | accepted |
| [0165](0165-pantry-add-box.md) | The pantry's add box has its own line with location chips: results float over the pantry, or fill a phone's screen; held foods are listed and can be restocked; Enter adds only an exact name; every add can be undone | web | accepted |
| [0166](0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md) | Food warnings and the week's pantry check follow a linked recipe: any depth for warnings, one level for the list | eaters, planning, pantry | accepted |
| [0167](0167-own-items-in-the-pantry.md) | The pantry also holds own items, the member's words beside catalogue foods: once per location by word key, linkable to a food, offered by every way in, and a recipe line the catalogue does not know is on hand by one | pantry | accepted |
| [0168](0168-printing-a-recipe.md) | Printing a recipe: the cookbook's print page for one recipe at `/api/households/{h}/recipes/{r}/print`, with the scale and units the recipe page shows, scale modes applied, a "Scaled" line when the scale is not 1 | recipes, print | accepted |
| [0169](0169-green-bars-new-type-and-two-greens.md) | Green bars and new colours, Bricolage Grotesque headings, two greens in the dark theme, larger controls, no Tags group in the side bar, and a count on Shopping | web | accepted |
| [0170](0170-sample-data-goes-through-the-api.md) | Sample data is a console program the AppHost starts on request: public API only, adds what is missing, dates relative to today, loopback only | tooling | accepted |
| [0171](0171-side-panel-undo-on-a-toast-and-drawn-covers.md) | One side panel that is a bottom sheet on a phone and can stand beside the page, one Undo at a time on a toast, the pantry removal undone, and a drawn cover for a recipe with no photo | web | accepted |
| [0172](0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md) | Each recipe on the list shows the household's newest verdicts, every filter is applied on the device with live counts and kept in the address, and "How was it?" asks after a recent cook | recipes, web | accepted |
| [0173](0173-the-recipe-page-and-how-it-went.md) | The recipe page starts with its picture or cover, one line of verdicts opens the panel "How it went", "How was it?" is the one form for a cook, the newest note stands above the steps, and a time in a step starts cook mode's timer | recipes, web | accepted |

| [0174](0174-tonight-is-the-first-page.md) | Tonight is the first page: the day's dinner, the next five days, what to use and buy, and "How was it?"; weeks are kept on the device, cook mode answers the planned meal and the phone's You tab goes | planning, web | accepted |
| [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md) | The week plan has a shelf of dinners placed by press or drag, a meal panel with no Save, Suggest in the same panel, and reads the kept week offline | planning, web | accepted |
| [0176](0176-the-list-beside-the-week.md) | The shopping list stands beside the week: a preview query with the adding rules, each planned meal remembers the scale it was added at, single things left out by line id, and a side panel in place of the dialog | planning, shopping, web | accepted |
| [0177](0177-the-shopping-list-by-type-or-by-dinner.md) | The shopping list by seven types or by dinner, with ticked things in a cart, one item in a side panel, an amount the household can change, and putting away that empties the cart | shopping, pantry, web | accepted |
| [0178](0178-the-pantry-with-use-first-and-a-panel.md) | The pantry with what to use first as tiles, a state that steps on a press and waits 0.6 s, one item in a side panel with the recipes that use it, a line for what is low or out, and the add box in the header | pantry, web | accepted |
| [0179](0179-cook-mode-get-ready-one-step-and-how-it-went.md) | Cook mode starts with Get ready, shows one step with timers named by ingredient, and ends with How was it? and What is left? | cooking, web | accepted |
| [0180](0180-the-recipe-page-is-the-editor.md) | The recipe page is the editor, one row open at a time, with Undo for every change and lines to check marked in place | recipes, web | accepted |
| [0181](0181-one-box-to-bring-in-a-recipe.md) | One box for a link, text, a photo or a file, a list of what is not saved yet with what waits, choosing among several recipes in a side panel, and the browser bookmark in a panel | import, web | accepted |
| [0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md) | A shelf of cookbook covers with a stored colour and one recipe's picture, sections named in place, side panels for a recipe, adding and sharing, Undo for taking out, and recipes marked as different for the household | cookbooks, web | accepted |
| [0183](0183-sign-in-at-the-set-table.md) | Sign in has one layout with a set table, the passkey as the main button, the way used last kept on the device, one register form and a welcome page | accounts, web | accepted |
| [0184](0184-check-an-import-with-its-photo-and-source.md) | An import is checked with its photo above the title, changed as on any recipe, and its source beside it with the lines to check highlighted; duplicates are plain lines | import, web | accepted |
| [0185](0185-show-the-photo-while-checking-an-import.md) | The photo an import was read from is shown while it is checked, as the upright copy the model was sent, made on request and not stored | import, web | accepted |
| [0186](0186-admin-in-blue-with-what-needs-a-look-first.md) | Admin is blue with its own bars, the overview starts with what needs a look, a household or account opens in a side panel, suspending and disabling offer Undo, and one rule says when a limit is close | platform, web | accepted |
| [0187](0187-account-people-first-and-rows-that-open-panels.md) | The account page shows the people you cook for first, then rows with their values that open one side panel | accounts, households, web | accepted |
| [0188](0188-a-shared-cookbook-in-the-apps-look.md) | A shared cookbook uses the cookbook page's look, with New, comment counts, food warnings and saved copies on its cards, comments in a side panel, What's new, and a choice of household on joining | cookbooks, web | accepted |
| [0189](0189-the-public-page-in-the-apps-look.md) | The public page of a cookbook has the app's colours, fonts and mark, a book for the cookbook, drawn covers from one data file shared with the web app, and ingredient amounts set apart without rewriting the line | cookbooks, web | accepted |
| [0190](0190-menus-as-cards-and-bars.md) | A menu says how many it is for and its dishes follow; the list is cards, one menu is a bar per dish ending at serving, on a 12-hour clock, with side panels | menus, web | accepted |
| [0191](0191-a-helm-chart-checked-on-every-change.md) | A Helm chart for Kubernetes: the pgvector chart as an optional dependency, versitygw, the migrator as an init container, secrets generated once and kept, installed on k3s on every change | platform | accepted |
| [0192](0192-a-large-household-generated-on-request.md) | A command on `sample-data` asks for numbers in an Aspire pop-up and generates a large household from written parts, through the same fillers; photos are reused, no Git LFS | tooling | accepted |
| [0193](0193-the-chart-is-published-with-the-images.md) | The Helm chart is published to ghcr.io by the Release workflow, once Images, one chart per image tag, with the tag as a three-part version | platform | accepted |
| [0194](0194-long-lists-draw-only-the-rows-near-the-view.md) | A long list draws only the rows near the view and keeps every row's title in place, and going back to a page returns to where it was left | web | accepted |
| [0195](0195-mcp-set-recipe-tags.md) | MCP `set_recipe_tags`: an assistant changes only a recipe's tags | MCP | accepted |
| [0196](0196-ingredients-named-in-a-step-are-found-when-shown.md) | The web app finds the ingredients a step names when it shows a recipe, and opens a mention's line in a popover; nothing found is stored | web | accepted |
| [0197](0197-landing-page-is-plain-html.md) | The landing page at kungfood.io is plain HTML in `doc/landing`, on its own Firebase Hosting site | docs | accepted |
| [0198](0198-household-model-keys-sealed-in-the-data-source.md) | A household's own model key is sealed in the Postgres data source under a key derived from the data protection secret, with its household, provider, region, address and model authenticated, for owners only | model, platform | accepted |
| [0199](0199-asking-with-a-households-own-key.md) | A household's own key answers its AI jobs with no fallback to the server's, the household names the model for OpenAI kinds, and its address is reached only if public | model, platform | accepted |
| [0200](0200-yt-dlp-in-the-api-image.md) | yt-dlp is in the API image, at a version and hash the repository names, last on the PATH so a mounted file wins | import, platform | accepted |
| [0201](0201-a-github-release-for-each-release-run.md) | Each Release run from main ends with a GitHub release named by the image tag, with the images, the chart version and the merged pull requests | platform | accepted |
