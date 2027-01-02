# Glossary

The words this project uses, each with one meaning. Plans and code use these names; if a plan disagrees, fix the plan.

## Households

| Term | Meaning |
|---|---|
| Account | The sign-in identity of one person: a unique email, a display name and one or more ways to sign in. |
| Dietary flag | A diet or avoidance an eater keeps, such as vegetarian or halal. A fixed list in `DietaryFlag`. |
| External login | An identity at an outside sign-in provider, such as Google, that belongs to an account ([ADR 0015](decisions/0015-google-sign-in.md)). |
| Phone | One sign-in of the mobile app to an account, listed on `/account` by the name the app gave; signing it out ends it ([ADR 0678](decisions/0678-the-api-accepts-the-mobile-apps-sign-in.md)). |
| Food an eater does not eat | A catalogue food kept on an eater as an allergy or as avoided ([ADR 0057](decisions/0057-foods-an-eater-does-not-eat.md)). |
| Eater | Someone who eats but may not log in, such as a child. Every member is also an eater ([ADR 0058](decisions/0058-eaters-in-the-web-app.md)). |
| Caller | Who is asking and the household they act in: an account id and a household id ([ADR 0007](decisions/0007-household-scoping.md)). |
| Household | The tenant. Owns recipes, plans and the shopping list. A new account starts one and owns it. |
| Instance admin | An account with authority over the whole server, above every household. Never sees a household's content. The first account made on a server is one; later ones are granted ([ADR 0134](decisions/0134-instance-admin.md)). Not a household Owner. |
| Invitation | An owner's offer to join their household, carried by a secret single-use token ([ADR 0014](decisions/0014-invitations.md)). |
| Member | A person with a login and a role in the household. May belong to several households. |
| Refusal | One way a use case says no, such as an email already taken. The HTTP transport turns it into a problem whose `type` is listed in `doc/problems.md`. |
| Role | A person's level of access, in a household (Owner or Member) or on a shared cookbook. |
| Sign-up invite | An instance admin's offer to make an account and a household of its own, even when sign-ups are invite only. A single-use token that works for 14 days and may be bound to one email ([ADR 0144](decisions/0144-sign-up-invites.md)). |
| Storage check | A run of the server over every household that compares the blob store with the storage ledger: a backfill adds a row for each object that has none, a reconcile reports objects with no row and rows with no object and deletes nothing ([ADR 0137](decisions/0137-storage-ledger.md)). |
| Storage quota | What one household may store: its own, else the server's saved default, else `Storage:HouseholdQuotaMb` (1 GB); 0 is no limit. At it, a member's new photo, file import or archive restore is refused with `storage-quota-reached` and nothing stored is removed ([ADR 0150](decisions/0150-storage-quotas.md)). |
| Close to a limit | A household's AI spend or storage, or the server's AI spend, from 90 % of its limit and under it; at the limit it is reached. No limit and a limit of 0 are neither ([ADR 0186](decisions/0186-admin-in-blue-with-what-needs-a-look-first.md)). Type: `LimitUse`. |
| Storage used | The exact bytes a household's stored blobs take, summed from its storage ledger and shown on `/account` as "Photos and files" ([ADR 0137](decisions/0137-storage-ledger.md)). |
| Suspended household | A household an instance admin has stopped: its members cannot open it, and what it hands out to outsiders reads as missing, until it is resumed. Nothing in it is deleted. |

## Recipes

| Term | Meaning |
|---|---|
| Recipe view | A person's last opening of one of their household's recipes, on the recipe page or in cook mode: only the time, private to them ([ADR 0207](decisions/0207-recently-viewed-is-kept-per-person.md)). |
| Cook log entry | A record that a recipe was cooked: date, scale, note and a verdict per eater ([ADR 0045](decisions/0045-cook-log.md)). "Cook log" is the collection. |
| Cookbook | A named, ordered collection of a household's recipes ([ADR 0041](decisions/0041-cookbooks.md)). A recipe can appear in many. |
| Cookbook section | A named run of a cookbook's recipes; a recipe is in one section of the cookbook or in none. The recipes in no section come first, then each section, which is the cookbook's one order ([ADR 0101](decisions/0101-sections-in-a-cookbook.md)). |
| Cookbook cover | A cookbook drawn as a book: its name on its colour, and the picture of one of its recipes, chosen by a member or else the first with a photo ([ADR 0182](decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md)). |
| Shopping list | A household's one list of things to buy, filled from recipes and by hand ([ADR 0048](decisions/0048-shopping-list.md)). |
| Device copy | The shopping list as the device last had it from the server, shown when offline ([ADR 0050](decisions/0050-offline-shopping-list.md)). |
| Change queue | The shopping list changes a device made while offline, kept in order and sent when the connection returns ([ADR 0050](decisions/0050-offline-shopping-list.md)). |
| Live notice | What the server sends connected devices when something changed: the entity and its new version, no data ([ADR 0049](decisions/0049-live-shopping-list.md)). |
| Pantry | What a household has in the house: its locations and the foods and own items stocked in each ([ADR 0079](decisions/0079-pantry-by-hand.md)). Type: `HouseholdPantry`. |
| Location (pantry) | A place the household names itself, such as Freezer. Its name is 1 to 40 characters and unique in the household ignoring case. Type: `PantryLocation`. |
| Stock | A catalogue food or an own item in one location with a state (have, low or out) and an optional exact amount. Each is in a location once. Type: `PantryStock`. |
| Own item | Something stocked in the pantry in the member's own words, because no catalogue food is it ([ADR 0167](decisions/0167-own-items-in-the-pantry.md)). |
| Contribution | What one ingredient line adds to a shopping item: its recipe, text, exact amount and scale. |
| Changed amount | How much of a shopping item the household chose to buy, in place of what its contributions come to ([ADR 0177](decisions/0177-the-shopping-list-by-type-or-by-dinner.md)). |
| Cart | The ticked items of the shopping list ([ADR 0177](decisions/0177-the-shopping-list-by-type-or-by-dinner.md)). |
| Cook mode | A full-screen layout for cooking, one step at a time ([ADR 0039](decisions/0039-cook-mode.md)). |
| Copy (of a shared recipe) | A copy of a shared recipe saved into your household, with the other household's name and a link to the original. The two are separate afterwards ([ADR 0096](decisions/0096-saving-a-copy-of-a-shared-recipe.md)). |
| Stamp (of a recipe) | A short hash of what a phone keeps of a recipe for one person, its page and its item in the list, which differs when any of that does ([ADR 0689](decisions/0689-a-stamp-for-each-recipe.md)). What the phone keeps is not a Copy (of a shared recipe), which is a new recipe, nor the Device copy, which is of the shopping list. |
| Ingredient group | A named section of ingredients ("Marinade", "Sauce"). A recipe with no sections has one unnamed group. |
| Ingredient line | One ingredient in a recipe: original text, quantity, unit, food, note, optional flag. The original text is always kept. |
| Ingredient line parser | The Kitchen engine function that reads free text into quantity, unit, food and note, with no AI. |
| Ingredient link | A span of a step's text that points at one ingredient line of the same recipe ([ADR 0019](decisions/0019-step-ingredient-links.md)). The app also finds mentions when it shows a recipe, and those are not stored ([ADR 0196](decisions/0196-ingredients-named-in-a-step-are-found-when-shown.md)). |
| Recipe history | The versions of one recipe, newest first. A member can restore an earlier one; the restore is a new version ([ADR 0017](decisions/0017-recipe-versions-as-snapshots.md)). |
| Recipe | Title, description, yield, times, photo, source, ingredient groups, step groups, tags and notes, with the original text kept beside the structure. |
| Recipe search | The box above the recipe list ([ADR 0037](decisions/0037-recipe-search.md)). |
| Tag | A short label on a recipe, part of the recipe and kept in its versions ([ADR 0038](decisions/0038-recipe-tags.md)). |
| Suggested tag | A tag an import offers from the page's own keywords, category and cuisine, or one a model offers for a cookbook's recipes ([ADR 0105](decisions/0105-suggested-tags.md)) or for the recipe in the editor ([ADR 0670](decisions/0670-suggested-tags-for-a-recipe.md)). |
| Search match | Where a search matched a recipe when not in the title ([ADR 0037](decisions/0037-recipe-search.md)). Type: `RecipeMatch`. |
| Yield | What a recipe makes: an amount and unit words such as "servings" ([ADR 0035](decisions/0035-yield-times-and-notes.md)). |
| Servings scaling | Choosing how many a recipe should make; the factor is the wanted amount over the yield's ([ADR 0035](decisions/0035-yield-times-and-notes.md)). |
| Share link | A public read-only link to a recipe or cookbook, using an unguessable, revocable token that may expire. |
| Public page | A cookbook's page at `/c/<token>`, or one recipe's at `/r/<token>`, that anyone with the link reads with no account and no script, turned on and off by any member ([ADR 0097](decisions/0097-a-public-page-for-a-cookbook.md), [ADR 0220](decisions/0220-a-public-link-for-one-recipe.md)). |
| Cookbook share | A cookbook one household lets another household read, comment on or edit, made by a link that works once for 7 days. Its role is `Viewer` (read), `Commenter` (also comment on its recipes) or `Editor` (also change its recipes and order, and take recipes out) ([ADR 0094](decisions/0094-sharing-a-cookbook-with-a-household.md), [ADR 0095](decisions/0095-editing-a-shared-cookbook.md), [ADR 0098](decisions/0098-comments-on-a-shared-recipe.md)). |
| Cookbook activity | What happened in a cookbook that another household has or reads, read from what is kept and not from a log: a recipe added, a recipe changed (a saved version after the first, not a tag rename), a recipe commented on. The newest 50 entries; an entry is new for a person when another household did it after they last looked ([ADR 0099](decisions/0099-activity-of-a-shared-cookbook.md)). |
| Recipe comment | What a person wrote about a recipe in one cookbook, plain text of up to 1000 characters, read by every household that has the cookbook and deleted by its writer or the household that has it ([ADR 0098](decisions/0098-comments-on-a-shared-recipe.md)). |
| Step | Text, its ingredient links, detected timers and an optional photo. |
| Step group | A named section of steps ("Mix", "Cook"), like an ingredient group. |
| Sub-recipe | A recipe used as an ingredient line of another recipe. |
| Verdict | One eater's reaction to a cooked meal: loved, liked, tolerated or refused, plus an optional note. |
| Version | A saved state of a recipe, with who saved it and when ([ADR 0017](decisions/0017-recipe-versions-as-snapshots.md)). |

## Kitchen and quantities

| Term | Meaning |
|---|---|
| Anchor ingredient | The one ingredient whose amount on hand sets the scale factor (factor = have / recipe amount). |
| Density | Grams per millilitre of a food, used to show volume as weight. Carries a source and a confidence. |
| Dimension | What a quantity measures: volume, mass, count, length or temperature. |
| Food | The shared master entry for an ingredient: names and aliases, category, aisle, densities, scale mode, substitutions. |
| Food catalogue | The shared list of known foods, each with other names, a category and an aisle ([ADR 0044](decisions/0044-food-catalogue.md)). |
| Food portion | What a measure of a food weighs, from USDA ([ADR 0046](decisions/0046-food-weights.md)). Type: `FoodPortion`. |
| Preparation | A word in a line that changes what a measure weighs, such as chopped ([ADR 0046](decisions/0046-food-weights.md)). |
| Unsized default | The count measure a line with no size word is taken to mean for a food ([ADR 0046](decisions/0046-food-weights.md)). Type: `Food.Unsized`. |
| Weight estimate | The grams of a line worked out from its food's portions when a recipe is read, never stored ([ADR 0046](decisions/0046-food-weights.md)). Type: `FoodWeight`. |
| Household weight | What one measure of a food weighs in a household's own kitchen. It replaces USDA's portions for that household, shows with no `~` and is never an estimate ([ADR 0130](decisions/0130-household-food-weights.md)). Types: `HouseholdFoodWeight`, `WeightSource.Household`. |
| Weight basis | The portion a line's weight was worked out from, for one of its measure: USDA's half cup chopped at 80 g is a cup, chopped, at 160 g ([ADR 0130](decisions/0130-household-food-weights.md)). Type: `WeightBasis`. |
| Kitchen engine | The pure C# library (`KungFood.Kitchen`) that does all quantity maths. It is the authority; the TypeScript port must match it. |
| Quantity | An exact amount with a unit, a kind and a dimension. Stored exact; rounded only at display time. |
| Quantity kind | Exact, Range, Approximate or ToTaste. |
| Scale | The factor a recipe is multiplied by, set by servings, a factor, an anchor ingredient or a pan size. |
| Scale mode | How a food responds to scaling: Linear, Discrete, Sublinear, Fixed or ToTaste. |
| Unit | A measure with a code, a dimension, a unit system and an exact factor to mL or g. |
| Unit system | A display preference: US customary, metric or by weight. |
| Weight view | A recipe shown in grams wherever a line has a weight ([ADR 0047](decisions/0047-weight-view.md)). |

## Import

| Term | Meaning |
|---|---|
| Import | Turning a source into a recipe through one pipeline, as a background job with progress. |
| Extracted recipe | What a page's schema.org data says about its recipe, with the author's wording kept ([ADR 0021](decisions/0021-recipe-page-reader.md)). Type: `ExtractedRecipe`. |
| Completeness score | Which of a name, ingredients, steps and an image an extracted recipe has ([ADR 0025](decisions/0025-model-fallback-for-imports.md)). |
| Import draft | What an import read from its page, for a person to review before anything is saved ([ADR 0022](decisions/0022-import-draft.md)). |
| Doubtful line | A draft line the parser read but that still looks wrong; flagged, never blocks saving ([ADR 0025](decisions/0025-model-fallback-for-imports.md)). |
| AI mark | What tells a member a model supplied part of a draft; they confirm it before saving ([ADR 0025](decisions/0025-model-fallback-for-imports.md)). |
| Readable text | The visible text of a page that goes to a model when the page's recipe data lacks a part ([ADR 0025](decisions/0025-model-fallback-for-imports.md)). |
| Import whose recipe was deleted | An import whose recipe a member deleted; only a small record stays ([ADR 0029](decisions/0029-deleting-a-recipe.md)). |
| Duplicate import | A recipe the household already has that a draft looks like ([ADR 0028](decisions/0028-duplicate-imports.md)). |
| Likely duplicates | Recipes of one cookbook that look like the same dish: saved from one page, matching names, or similar names and ingredients; grouped, and shown for the member to remove ([ADR 0103](decisions/0103-likely-duplicates-in-a-cookbook.md)). |
| Different recipes | Two recipes a member said are not the same dish; remembered for the household, so they are never likely duplicates again ([ADR 0182](decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md)). Type: `RecipePair`. |
| Provenance | What a recipe saved from an import records about where it came from, set once when saved ([ADR 0024](decisions/0024-saving-an-import-with-provenance.md)). |
| Snapshot | The raw HTML, file or screenshot kept with its URL, fetch time and hash, so re-extraction is possible. |
| Pasted text | A recipe a member pasted as text instead of giving an address ([ADR 0027](decisions/0027-importing-pasted-text.md)). |
| Scan reading | One vision call that reads a file code found no text in ([ADR 0031](decisions/0031-reading-scans-and-photos-with-a-model.md)). |
| Uploaded file | A recipe a member uploaded as a PDF, a Word file or a photo ([ADR 0030](decisions/0030-importing-an-uploaded-file.md)). |
| Import bookmark | The bookmark "Send to Kung Food" that hands the page open in a member's browser to an import, with no fetch by the server ([ADR 0100](decisions/0100-importing-the-page-open-in-the-browser.md)). |
| Share target | The installed app's place in a phone's share sheet: sharing a page or text opens the import page filled in, and nothing is imported until the member presses "Get the recipe" ([ADR 0124](decisions/0124-sharing-to-the-installed-app.md)). |
| Found recipe | One of the recipes code finds in text that holds several ([ADR 0032](decisions/0032-several-recipes-in-one-document.md)). |
| Waiting for a choice | The import state `NeedsChoice`: a member must choose which of several recipes to import ([ADR 0032](decisions/0032-several-recipes-in-one-document.md)). |
| Child import | The import made from one recipe a member chose out of a document that holds several ([ADR 0032](decisions/0032-several-recipes-in-one-document.md)). |
| Import queue | The household's unfinished imports, newest first: "Not saved yet" ([ADR 0032](decisions/0032-several-recipes-in-one-document.md)). |
| Discarded import | An import a member discarded before saving; only a small record stays ([ADR 0032](decisions/0032-several-recipes-in-one-document.md)). |
| Source | Where a recipe came from: a site URL, pasted text, photo, PDF and so on. Each kind of source has its own reader port, such as `IRecipePageReader` or `IPaprikaRecipeReader`. |

## Planning

| Term | Meaning |
|---|---|
| Leftovers | A planned meal that eats what was cooked before. It may name the earlier recipe meal of the same week it is of ([ADR 0053](decisions/0053-leftovers-in-the-week-plan.md), [ADR 0692](decisions/0692-leftovers-and-something-else.md)). |
| Preference (for the week) | A wish the week solver keeps by points, never against a night's rules: meals of a kind (a tag, a protein group or meatless) between a minimum and a maximum, a kind on a day, a food to use or a food to avoid. The answer says whether each is met ([ADR 0077](decisions/0077-preferences-for-the-week.md)). Type: `WeekPreference`. |
| Wish (for the week) | What a member writes in their own words in the Suggest sheet. A model reads it into preferences and night limits, code guards the answer, and nothing applies until the member presses Suggest ([ADR 0078](decisions/0078-wishes-for-the-week.md)). Type: `WeekWishes`. |
| Planned meal | One slot in a week plan: a recipe at a scale, eating out, leftovers or something else ([ADR 0051](decisions/0051-week-plan-by-hand.md), [ADR 0692](decisions/0692-leftovers-and-something-else.md)). |
| Planned meal outcome | How a planned recipe meal went: none, cooked or skipped ([ADR 0054](decisions/0054-how-did-it-go.md)). |
| Calendar feed | A household's planned meals as an iCalendar address a calendar app subscribes to ([ADR 0060](decisions/0060-calendar-feed.md)). |
| Authorization server | The part of the app that gives an assistant a token after a member allows it, by OAuth ([ADR 0080](decisions/0080-oauth-authorization-server.md)). |
| Client ID Metadata Document | The JSON an assistant publishes at its `client_id` address to say its name and redirect addresses; the only way this server knows a client ([ADR 0080](decisions/0080-oauth-authorization-server.md)). |
| Consent | A member's answer to an assistant's request to connect: allow or deny, in one household, with the permissions chosen ([ADR 0080](decisions/0080-oauth-authorization-server.md)). |
| Access token | A secret a member makes so an assistant can reach the household's data through the MCP server ([ADR 0061](decisions/0061-mcp-server-with-access-tokens.md)). Type: `AccessToken`. |
| Token permission | What an access token may do besides read ([ADR 0062](decisions/0062-mcp-shopping-list-changes.md), [ADR 0063](decisions/0063-mcp-week-plan-tools.md), [ADR 0064](decisions/0064-mcp-save-recipe.md)). Type: `AccessTokenPermissions`. |
| MCP server | The `/mcp` endpoint of the main host, for a member's own assistant ([ADR 0061](decisions/0061-mcp-server-with-access-tokens.md)). |
| Eating out | A planned meal with no recipe and scale 1: a place in the plan with who eats and a note. |
| Something else | A planned meal with no recipe, called what the member typed, such as "Frozen pizza" ([ADR 0692](decisions/0692-leftovers-and-something-else.md)). Kind: `Custom`. |
| Week plan | A household's planned meals for a week, named by its Monday ([ADR 0051](decisions/0051-week-plan-by-hand.md)). |
| Menu | The planned meal for one day: a name, a day, a serving time, how many people it is for and its dishes, with a timeline counted back from serving ([ADR 0156](decisions/0156-menus-with-a-timeline.md)). Not a screen's dropdown menu. Type: `Menu`. |
| Dish | A recipe on a menu at a scale. It keeps the recipe's title from when it was added and reads as gone when the recipe is deleted. Type: `MenuDish`. |

## Pantry and shopping

| Term | Meaning |
|---|---|
| Pantry fit | For each ingredient line of a recipe, whether it is on hand, to buy, a staple the pantry does not list, or unrecognised by the food list; a to-buy line with a usable substitute is a substitute line; the recipe's missing foods are the rest of those to buy ([ADR 0090](decisions/0090-pantry-fit-on-recipes.md), [ADR 0092](decisions/0092-curated-substitutes.md)). |
| Pantry item | A food or own item in a location with a stock level and an optional amount and use-by date. |
| Use-by date | The day a pantry item should be used by: a calendar day on one stock, set only while it is have or low and cleared when it is out ([ADR 0091](decisions/0091-use-by-dates.md)). Suggest meals prefers a meal that uses a food before its date. |
| Shelf | The row of recipes at the foot of the week plan, from which a dinner is placed on a day ([ADR 0175](decisions/0175-the-week-plan-has-a-shelf-and-a-panel.md)). |
| Shopping list | The household's single list and source of truth ([ADR 0048](decisions/0048-shopping-list.md)). |
| Shopping list item | One entry on the shopping list: a food, quantity, unit, source recipes, store and aisle. |
| Stock level | A pantry item's fuzzy state: have, low or out. Exact amounts are opt-in per item. |
| Substitution | A row of a hand-written table: one food can be replaced by foods the pantry has, with the ratio and any caveat in a sentence. Used when a recipe line's food is to buy ([ADR 0092](decisions/0092-curated-substitutes.md)). |
| Similar food | A food of a hand-written group that does much the same job as a recipe line's food and is on hand. Named on the line as a hint, not a substitute: the line is still to buy ([ADR 0110](decisions/0110-similar-foods.md)). |
| Suggestion | What a model proposed on a recipe line that is to buy: up to three foods on hand and a short sentence. Read by the member and kept only while the page is open: the line is still to buy ([ADR 0113](decisions/0113-a-models-substitute-suggestion.md)). |

## AI and proposals

| Term | Meaning |
|---|---|
| MCP server | The endpoint that lets a user's own Claude or ChatGPT drive the app through intent-level tools. |
| Budget cap | What one household may spend on model calls in a calendar month ([ADR 0023](decisions/0023-model-gateway.md)). Its own, else the server's saved default, else `Models:MonthlyCapUsd` ([ADR 0145](decisions/0145-admin-households-and-model-budgets.md)). It neither holds nor counts calls on the household's own key ([ADR 0203](decisions/0203-own-key-calls-are-outside-the-budget.md)). Type: `ModelBudget`. |
| Model ceiling | What every household together may spend on model calls in a calendar month, saved on the admin Limits page; none until saved. At or over it no model is asked, whatever a household's own budget ([ADR 0155](decisions/0155-server-wide-model-ceiling.md)). Calls on a household's own key are outside it ([ADR 0203](decisions/0203-own-key-calls-are-outside-the-budget.md)). Type: `ModelCeiling`. |
| Capability | A job asked of a model, such as extracting a recipe; a caller names a capability, never a model ([ADR 0023](decisions/0023-model-gateway.md)). |
| Model gateway | The port (`IModelGateway`) for server-side AI jobs ([ADR 0023](decisions/0023-model-gateway.md)). |
| Model key | A household's own API key for a model provider, with the region, address or model that provider takes, saved by an owner, sealed in the database and never given back ([ADR 0198](decisions/0198-household-model-keys-sealed-in-the-data-source.md)). It answers the household's AI jobs ([ADR 0199](decisions/0199-asking-with-a-households-own-key.md)). |
| Proposal | A change awaiting approval. AI output is saved only this way. Suggested meals are a proposal made by code ([ADR 0055](decisions/0055-suggest-meals-by-code.md)). |

## Architecture

| Term | Meaning |
|---|---|
| API level | A whole number a server gives at `/api/server`, raised when the API gains something an app will need or loses something it used. An app written for level N works when `oldestAppLevel <= N <= apiLevel`. A kept copy in `src/web/released-apps` is named for its app's level ([ADR 0680](decisions/0680-a-server-says-its-api-level.md)). |
| Golden fixture | A shared table of inputs and expected outputs that both the C# and TypeScript Kitchen engines must pass. |
| Port | An interface in `KungFood.Repositories` that a data source implements, such as `IRecipeRepository`. |
| Blob | A file kept for a household (a photo, an upload, an original), with its content type ([ADR 0008](decisions/0008-s3-emulator-and-blob-keys.md)). |
| Adapter | A class that implements a port, inside a data source. |
| Data source | A library under `src/DataSources` that holds the adapters for one kind of outside system. |
| Image processor | The port `IImageProcessor`: reads an image's facts and writes resized AVIF or WebP copies ([ADR 0002](decisions/0002-managed-image-processing.md)). |
| Import photo | The picture an imported page names, copied once in the background and offered at review ([ADR 0034](decisions/0034-the-photo-of-an-imported-recipe.md)). |
| Recipe photo | A recipe's one photo, kept beside the recipe and outside its versions ([ADR 0033](decisions/0033-recipe-photos.md)). |
| Blurhash | A short text that stands for a blurred copy of a picture, painted before the photo arrives ([ADR 0033](decisions/0033-recipe-photos.md)). |
| Variant | A resized copy of a photo in AVIF or WebP; the original is always kept ([ADR 0033](decisions/0033-recipe-photos.md)). |
| Contract test | One test class in `KungFood.Testing` that states what every implementation of a port does. |
| Interactor | A Wolverine handler. A slice's handlers are in one `<Area>Handlers` class for each of its jobs ([ADR 0001](decisions/0001-wolverine-for-messaging.md), [ADR 0221](decisions/0221-handler-classes-by-job.md)). |
| Slice | One area of use cases: its commands and queries, and its handlers. |
| Transport | A way in to the core (HTTP API, MCP tool, background job). It maps a request to a command and contains no logic. |

## Words to avoid


| Avoid | Use |
|---|---|
| Food master, food master table | Food |
| RecipeIngredient | Ingredient line |
| Rating, rated | Verdict |
| Plan slot, slot | Planned meal |
| Draft (alone) | Import draft |
| Commit (a plan) | Accept (a proposal) |
| List (alone) | Shopping list |
