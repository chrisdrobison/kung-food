# Glossary

The words this project uses, each with one meaning. Plans and code use these names; if a plan disagrees, fix the plan.

## Households

| Term | Meaning |
|---|---|
| Account | The sign-in identity of one person: a unique email, a display name, and one or more ways to sign in (passkeys, external logins). Joining a household makes an account a member of it. |
| Dietary flag | A diet or avoidance an eater keeps, such as vegetarian, nut free or halal. A fixed list in `DietaryFlag`; the planner treats each as a hard constraint. |
| External login | An identity at an outside sign-in provider, such as Google, that belongs to an account: the provider's name and the provider's stable subject, never an email. Linking one lets either way in reach the same account. Type: `ExternalLogin`. |
| Food an eater does not eat | A catalogue food id kept on an eater with a kind, Allergy or Avoids (at most 50 per eater). A recipe with a line matched to one names it, and Suggest meals leaves the recipe out ([0057](decisions/0057-foods-an-eater-does-not-eat.md)). Covers only that food: peanut does not cover peanut butter. Not a promise of safety. Types: `EaterFoodExclusion`, `FoodExclusionKind`, `RecipeFoodConflict`. |
| Eater | Someone who eats but may not log in, such as a child. Has a name, dietary flags and gives verdicts. Every member is also an eater, with the member's account id as the eater id, and is listed without being added. Added, renamed and removed on the account page under "People who eat here" ([0058](decisions/0058-eaters-in-the-web-app.md)); a member is not renamed or removed there. |
| Caller | Who is asking and the household they act in: an account id and a household id. Made only by resolving a member of that household, and carried by every household-scoped command and query. Type: `Caller`. |
| Household | The tenant. Owns recipes, pantry, plans and the shopping list, and every query and command is scoped to one. A new account starts one and owns it. |
| Invitation | An owner's offer to join their household, carried by a secret token. Open for seven days (`InvitationRules.Lifetime`), usable once, and withdrawn by revoking. Only the hash of the token is stored. Accepting it makes the signed-in person a Member. Type: `Invitation`. |
| Member | A person with a login and a role in the household. May belong to several households. |
| Refusal | One way a use case says no, for example an email already taken. It is an `Error` class in `KungFood.Application`, carried in a FluentResults `Result`, and the HTTP transport turns it into a problem details body whose `type` is listed in `doc/problems.md`. |
| Role | A person's level of access, either in a household (Owner or Member) or on a shared cookbook (Viewer, Commenter, Editor, Owner). |

## Recipes

| Term | Meaning |
|---|---|
| Cook log entry | A record that a recipe was cooked: date, scale, note, and a verdict per eater. "Cook log" is the collection of these. |
| Cookbook | A named, ordered collection of a household's recipes (built: no sections yet; see [0041](decisions/0041-cookbooks.md)). A recipe lives in one household and can appear in many cookbooks. |
| Shopping list | A household's one list of things to buy, filled from recipes and by hand. Lines of the same catalogue food merge into one item that keeps each contribution (recipe, line text, exact amount), so removing a recipe removes only its share ([0048](decisions/0048-shopping-list.md)). |
| Device copy | The shopping list as the device last had it from the server, with its version and when it was last in step; shown when offline. Kept in the offline store and cleared at sign-out ([0050](decisions/0050-offline-shopping-list.md)). |
| Change queue | The changes (check, add, delete) a device made to the shopping list while it could not reach the server, kept in order on the device and sent when the connection returns. An added item carries an id made on the device, so sending it twice adds it once ([0050](decisions/0050-offline-shopping-list.md)). |
| Live notice | What the server sends a household's connected devices when something changed: the entity and the version it is now at, no data. A device that holds a lower version reads again ([0049](decisions/0049-live-shopping-list.md)). |
| Contribution | What one ingredient line adds to a shopping item: the recipe it came from, its text, its exact amount at the scale chosen and the scale. |
| Cook mode | A full-screen layout for cooking: one step in large type, that step's ingredients, timers, screen kept awake. |
| Fork | A copy of a shared recipe saved into your household ("save a copy"), with attribution and a link to the original. |
| Ingredient group | A named section of ingredients ("Marinade", "Sauce"). A recipe with no sections has one unnamed group. Order is preserved. |
| Ingredient line | One ingredient in a recipe: original text, quantity, unit, food (or sub-recipe), preparation note, optional flag, scale mode override. The original text is always kept. |
| Ingredient line parser | The Kitchen engine function that reads free text into a quantity, unit, food and note with no AI. Text it cannot read comes back as the original with no parts. |
| Ingredient link | A span of a step's text that points at one ingredient line of the same recipe: line id, start and length in UTF-16 code units. The text stays plain; deleting the line drops the link and keeps the text. Type: `IngredientLink`. |
| Recipe history | The versions of one recipe, newest first, each with who saved it and when and the changes since the version before. A member can restore an earlier version; the restore is itself a new version. |
| Recipe | Title, description, yield, times, photos, source, ingredient groups, step groups, tags and notes, with the original text kept beside the structure. Every save is a version. |
| Recipe search | The box above the recipe list. Matches a recipe when its title, ingredient lines, notes or steps hold the query's words in any form (English stems, accents ignored), or its title or ingredient lines hold a word that nearly spells one (trigram word similarity of at least 0.6). Ranked by full-text rank, then similarity, then newest; at most 50; a query over 200 characters is refused. Kept per recipe in the search document, written with the recipe. See [ADR 0037](decisions/0037-recipe-search.md). |
| Tag | A label of 1 to 40 characters on a recipe (at most 20 per recipe). Two labels that differ only in case or accents are the same tag; the label shown is the one typed (`TagKey` decides sameness). Part of the recipe, kept in its versions. A household's tags are those of its recipes. See [ADR 0038](decisions/0038-recipe-tags.md). |
| Suggested tag | A tag an import offers from the page's own keywords, category and cuisine, read by code; the review editor starts with them as ordinary tags. |
| Search match | Where a search matched a recipe when not in the title: a kind (`Tag`, `Ingredient`, `Note`, `Step`) and the whole ingredient line or a snippet of at most 120 characters. Absent when the title matched. Type: `RecipeMatch`. |
| Yield | What a recipe makes: an exact amount (optional, with an optional higher end of a range) and unit words such as "servings" or "cookies", at least one of the two. A yield of words only cannot drive servings scaling. Read from a page's words by `YieldReader`, never by a model. Type: `RecipeYield`. |
| Servings scaling | Choosing how many a recipe should make. The factor is the exact wanted amount over the yield's amount (the low end of a range), found by the Kitchen engine's `ServingsScale`; it scales every ingredient like any other factor and the yield with it. Needs a yield with an amount. |
| Share link | A public read-only link to a recipe or cookbook, using an unguessable, revocable token that may expire. |
| Step | Text, its ingredient links, detected timers, and an optional photo. Steps are grouped the way ingredients are. |
| Step group | A named section of steps ("Mix", "Cook"), like an ingredient group. A recipe with no sections has one unnamed group. Order is preserved. |
| Sub-recipe | A recipe used as an ingredient line of another recipe. Its quantities flow into the shopping list. |
| Verdict | One eater's reaction to a cooked meal: loved, liked, tolerated or refused, plus an optional note. |
| Version | A saved state of a recipe. Every save keeps one, with who saved it and when, so any edit can be reversed. The recipe's `version` is the number of its latest save: it starts at 1 and rises on each update or restore, so an update made from an out-of-date copy is refused. |

## Kitchen and quantities

| Term | Meaning |
|---|---|
| Anchor ingredient | The one ingredient whose amount on hand sets the scale factor (factor = have / recipe amount). |
| Density | Grams per millilitre of a food, used to show volume as weight. Carries a source and a confidence. |
| Dimension | What a quantity measures: volume, mass, count, length or temperature. |
| Food | The shared master entry for an ingredient: names and aliases, category, aisle, densities, scale mode, substitutions. |
| Food catalogue | The shared list of known foods, each with other names ("scallion" for "green onion"), a category and an aisle. A checked-in file loaded into Postgres by the migrator. It holds no household data, and the match of a line to a food is worked out when a recipe is read, never stored on the recipe ([ADR 0044](decisions/0044-food-catalogue.md)). |
| Food portion | What a measure of a food weighs, from USDA: a measure (`cup`, `tbsp`, `tsp`, `floz`, a size such as `large`, or a piece such as `clove`), an optional preparation (`chopped`, `sliced`), an amount and exact grams. Kept on the food, loaded from `food-weights.json` ([ADR 0046](decisions/0046-food-weights.md)). Type: `FoodPortion`. |
| Preparation | A word in a line that changes what a measure weighs: a cup of chopped onion is not a cup of sliced onion. A fixed list (`PortionPreparations`), read from the line text by code. |
| Unsized default | The count measure (`large` for an egg) a line with no size or piece word is taken to mean for a food that has one, set in `foods.json`; any other food reads it as `medium`. Type: `Food.Unsized`. |
| Weight estimate | The grams of a line worked out from its food's portions by `FoodWeigher` when a recipe is read, never stored. Carries `source: "usda"` and `estimate: true`; absent when no portion fits. Type: `FoodWeight`, API field `weight`. |
| Kitchen engine | The pure C# library (`KungFood.Kitchen`) that does all quantity maths: units, scaling, rounding. It is the authority; the TypeScript port must match it. |
| Quantity | An exact amount with a unit, a kind and a dimension. Stored exact and unrounded; rounding happens at display time. |
| Quantity kind | Exact, Range, Approximate or ToTaste. |
| Scale | The factor a recipe is multiplied by, set by servings, a factor, an anchor ingredient or a pan size. |
| Scale mode | How a food responds to scaling: Linear, Discrete, Sublinear, Fixed or ToTaste. Set on the food, overridable on an ingredient line. |
| Unit | A measure with a code, a dimension, a unit system and an exact factor to mL or g. |
| Unit system | A display preference: US customary, metric or by weight. Set per user, overridable per recipe view. Today the unit control on a recipe offers US, Metric and Weight, kept per recipe on the device; no per-user default yet. |
| Weight view | A recipe shown in grams wherever a line has a weight: a stated weight as the metric view shows it, an estimate from the API scaled by the recipe's scale and marked `~` ("about 250 g, estimated"), a volume under one US tablespoon and any line with no weight as the metric view shows it ([ADR 0047](decisions/0047-weight-view.md)). Engine: `WeightViewDisplay`. |

## Import

| Term | Meaning |
|---|---|
| Import | Turning a source into a recipe through one pipeline, as a background job with progress. |
| Extracted recipe | What a page's schema.org JSON-LD or microdata says about its recipe, with the author's wording kept: title, ingredient lines in order (and the same lines under the headings of the page's recipe plugin, when they match exactly), step sections, yield, times, image URL, author, source and description, and which method found it. Read by `IRecipePageReader`. Type: `ExtractedRecipe`. |
| Completeness score | Which of four parts an extracted recipe has: a name, at least two ingredients, at least one step, an image. Without a name, ingredients or steps it is poor and the page goes on to the model fallback ([ADR 0025](decisions/0025-model-fallback-for-imports.md)); a missing image alone does not. Type: `CompletenessScore`. |
| Import draft | What an import read from its page, for a person to review before anything is saved: the title, ingredient groups (the page recipe plugin's headings when its lines match the structured ones, else one unnamed group) whose lines keep the page's original text beside the parser's exact quantity, unit, food and note (a line the parser could not read is kept as written and flagged unsure), step groups, notes, yield, times, image URL, author, source URL, which method read it and its completeness. Built from an extracted recipe by a pure function, stored on the import and returned with it once its state is drafted. Type: `ImportDraft`. |
| Doubtful line | An import draft line the parser did read, with a food, but that still looks read wrongly: the food has a digit or a fraction glyph, or starts with `x` or `×`, or the line has a number and no quantity (`juice of ½ lemon`). Different from an unsure line, which the parser could not read at all. It is asked of the model with the unsure lines, flagged on the review screen until the member edits its quantity, unit or food, and never blocks saving. Type: `ImportDraftLine.Doubtful`, rule `LineDoubt`. |
| AI mark | What tells a member that a model supplied part of an import draft: a part (the title, the ingredients or the steps) copied from the page's text because the page's recipe data lacked it, or an ingredient line the parser could not read and a model did, with every number and the food found in the line. The member must confirm them before the recipe is saved (`aiReviewed`). Types: `AiFilledParts`, `ImportDraftLine.SuggestedByAi`. |
| Readable text | The visible text of a page, cut at 24,000 characters, that goes to a model when a page's recipe data lacks a part. A quote from a model counts only when it is found in this text. Port: `IReadableText`. |
| Import whose recipe was deleted | An import whose saved recipe a member deleted: the recipe (with its versions) and the import's page snapshot, pasted text or uploaded file are removed, and the import stays as a small record of the address, who imported it and when, and who deleted the recipe and when. State `RecipeDeleted`, final; it has no snapshot, draft or recipe id. Any recipe can be deleted, imported or written by hand; the web app asks once and the server does not. See [ADR 0029](decisions/0029-deleting-a-recipe.md). |
| Duplicate import | A recipe the household already has that an import's draft looks like, found when the draft is made: same source (the canonical form of the import's address, final or requested, equals the recipe's source address) or similar content (nearly the same title and nearly the same foods). Kept on the draft, at most five, strongest first; a snapshot, so a listed recipe may be gone later. It tells the member and never blocks saving. Types: `ImportDuplicate`, `DuplicateReason`, `DuplicateCheck`. See [ADR 0028](decisions/0028-duplicate-imports.md). |
| Provenance | What a recipe saved from an import records (for pasted text there is no address and the method is `PastedText`; for an uploaded file there is no address, the method is `DocumentText` and the file's name is kept), set once when it is saved and never changed by later edits: the page's final address, which structured data was read (JSON-LD or microdata), the import it came from (which holds the snapshot), when the page was fetched and the version of the ingredient line parser (`IngredientLineParser.Version`). The model version joins it when a model reads a page. Stamped from the import, never taken from the request. Null for a recipe written by hand. Type: `RecipeProvenance`. |
| Snapshot | The raw HTML, file or screenshot kept with its URL, fetch time and hash, so re-extraction is possible. For a web address it is a `PageSnapshot`: the blob, the final URL after redirects, fetch time, SHA-256, content type and size. |
| Pasted text | A recipe a member pasted as text instead of giving an address. It is an import of kind `Text`: the text is its snapshot, a pure reader (`PastedTextReader`) finds the title and the lines under Ingredients and Method headings, and the review, model fallback and save are the same as for a page. Text with neither heading is `Unsplit`: the title line plus one step holding the rest, to sort by hand. Provenance method `PastedText`, no address. See [ADR 0027](decisions/0027-importing-pasted-text.md). |
| Scan reading | One vision call (`ReadRecipeFromImage`) that reads a file code found no text in: a PDF with no text layer (sent as the PDF, at most 10 pages), a JPEG, PNG or HEIC photo (made an upright JPEG of at most 2,000 px with its metadata stripped), or the pictures of a `.docx` with no text (at most 10, in order). Its draft has method `ImageRead`, every part marked as AI's, and is saved only after the member confirms it; there is no text to check it against. See [ADR 0031](decisions/0031-reading-scans-and-photos-with-a-model.md). |
| Uploaded file | A recipe a member uploaded as a PDF, a Word `.docx` file or a photo, at most 10 MB (a file with no text is a scan reading, below). It is an import of kind `File`: the file is its snapshot (named by `Import.FileName`), `IDocumentText` takes the text out of it, `PastedTextReader` reads that text, and the review, model fallback and save are the same as for pasted text. Type is judged from the bytes (`ImportFileTypes`). Provenance method `DocumentText`, kind `File`, no address, with the file name. See [ADR 0030](decisions/0030-importing-an-uploaded-file.md). |
| Found recipe | One of the recipes `RecipeSplitter` finds in text that holds several (pasted text, or the text of a PDF or Word file): a title line with its own Ingredients heading below it. Has a place (index), a title, counts of ingredient lines and steps, its first three ingredient lines and its own part of the text. Never stored; computed again from the stored file each time. Type: `FoundRecipe`. See [ADR 0032](decisions/0032-several-recipes-in-one-document.md). |
| Waiting for a choice | The import state `NeedsChoice`: the file or text holds several recipes and no draft is built until a member chooses which to import. The import stays in it so more can be chosen later. |
| Child import | The import made from one recipe a member chose out of a document that holds several. It records its parent's id and its place in the document, has the parent's kind (File or Text) and file name, and keeps its own part of the text as its own `text/plain` snapshot, so it is drafted, reviewed, saved and removed like any import. Choosing the same recipe again answers the existing child. The child of "import it all as one recipe" holds the whole text and has place -1. |
| Import queue | The household's imports that are not finished (queued, fetched, waiting for a choice, drafted, failed), newest first, at most 50: what the import screen lists as "Imports in progress". Saved, discarded and recipe-deleted imports are not in it. |
| Discarded import | An import a member discarded while it was waiting for a choice, drafted or failed: its stored file, text or page is removed and only a small record stays. State `Discarded`, final. Different from an import whose recipe was deleted. |
| Source | Where a recipe came from: a site URL, pasted text, photo, PDF, DOCX, Drive file, app export and so on. Each source type is an adapter behind the `IRecipeSource` port. |

## Planning

| Term | Meaning |
|---|---|
| Leftovers | A planned meal that eats what an earlier recipe meal of the same week cooked ([0053](decisions/0053-leftovers-in-the-week-plan.md)). It must follow its source meal, on a later day or later in the same day, and the source meal's scale must cover it; by hand the order is enforced and the scale is offered, not checked. Removing the source removes its leftovers. |
| Planned meal | One slot in a week plan: a recipe at a scale, or "eating out" (built by hand, [0051](decisions/0051-week-plan-by-hand.md)), or leftovers of an earlier recipe meal of the week (built by hand, [0053](decisions/0053-leftovers-in-the-week-plan.md)). |
| Planned meal outcome | How a planned recipe meal went: none, cooked (a cook log entry that remembers the meal, [0054](decisions/0054-how-did-it-go.md)) or skipped ("Did not cook it", undoable). A meal asks "How did it go?" when its day is today or earlier on the device and it has no outcome. |
| Calendar feed | A household's planned meals as an iCalendar address a calendar app subscribes to ([0060](decisions/0060-calendar-feed.md)). One per household, off until a member turns it on; its address is `/api/calendar/{secret}.ics`, the 43-character secret is shown once and only its hash is kept, and anyone with it reads the plan until a member makes a new address or turns the feed off. It holds the weeks from four before the current one to twelve after it, one all-day event per meal. |
| Access token | A secret a member makes on `/account` so an assistant such as Claude Code can read the household's recipes, plan and shopping list through the MCP server ([0061](decisions/0061-mcp-server-with-access-tokens.md)), with the permission *Change the shopping list*, change that list ([0062](decisions/0062-mcp-shopping-list-changes.md)), and with *Change the meal plan*, add meals to a week ([0063](decisions/0063-mcp-week-plan-tools.md)). It is `kf_` and 43 URL-safe characters, shown once; only its hash is kept, with a name, when it was made and last used. At most 10 per member; revoking works at once. Its permissions are chosen when it is made and never changed; every token that existed before permissions is read only. Apart from that it changes nothing, and the session cookie never stands in for it. Type: `AccessToken`; permission: `AccessTokenPermissions`. |
| Token permission | What an access token may do besides read: any of *Change the shopping list* and *Change the meal plan* (add only), none being *Read only* (the default). A tool the token lacks the permission for is not listed to it and is refused if called. Type: `AccessTokenPermissions` (flags, a set; a later permission is a new flag). |
| MCP server | The `/mcp` endpoint of the main host: Model Context Protocol over stateless Streamable HTTP, with five read-only tools (`search_recipes`, `get_recipe`, `get_week_plan`, `propose_week_plan`, `get_shopping_list`) and, for a token with the permission, `update_shopping_list`, `commit_week_plan` and `save_recipe`, for a member's own assistant, reached only with an access token in an `Authorization: Bearer` header. |
| Eating out | A planned meal with no recipe and scale 1: a place in the plan with who eats and a note. |
| Week plan | A household's planned meals for a week, named by its Monday. A member can fill it by hand or ask for suggested meals for its empty days ([0055](decisions/0055-suggest-meals-by-code.md)); the full planner will propose the whole week, and accepting it will produce the shopping list. A member can already put its recipes on the shopping list in one step ([0052](decisions/0052-shopping-list-from-a-week.md)), and the week remembers when. |

## Pantry and shopping

| Term | Meaning |
|---|---|
| Pantry fit | For each ingredient of a recipe, whether it is on hand, on hand with a substitute, or missing. |
| Pantry item | A food in a location with a stock level (have, low, out) and an optional amount and use-by date. |
| Shopping list | The household's single list and source of truth. Duplicates merge with unit maths, each line keeps its source recipes, and pantry stock is subtracted. |
| Shopping list item | One entry on the shopping list: a food, quantity, unit, source recipes, store and aisle. Unresolved free text stays a plain item. |
| Stock level | A pantry item's fuzzy state: have, low or out. Exact amounts are opt-in per item. |
| Substitution | A rule that one food can replace another, with a ratio and caveat. Found by curated rule, then embedding similarity, then LLM judgement. |

## AI and proposals

| Term | Meaning |
|---|---|
| MCP server | The endpoint that lets a user's own Claude or ChatGPT drive the app through intent-level tools. |
| Budget cap | What one household may spend on model calls in a calendar month (UTC), in US dollars; default $1.00, set by the operator. At or over it a call is refused with a reason before anything is sent. Type: `ModelBudget`. |
| Capability | A job asked of a model, such as extracting a recipe. A caller names a capability, never a model; a routing table in configuration maps it to a model and its price on the configured provider. Type: `ModelCapability`. |
| Model gateway | The port (`IModelGateway`) for server-side AI jobs. A job names a capability, not a model; the answer is typed and checked against the schema of its type, or the model is unavailable. |
| Proposal | A change awaiting approval: import draft, pantry items, week plan, cookbook reorganisation, density estimate. Has a diff, accept, edit, reject, and undo after accept. AI output is saved only this way. The suggested meals for a week's empty days are a proposal made by code, not AI ([0055](decisions/0055-suggest-meals-by-code.md)): shown, never stored, and added only on accept. |

## Architecture

| Term | Meaning |
|---|---|
| Golden fixture | A shared table of inputs and expected outputs that both the C# and TypeScript Kitchen engines must pass. Change the fixtures first. |
| Port | An interface in `KungFood.Repositories` that a data source implements, such as `IRecipeStore` or `IModelGateway`. Interfaces only, one per file. |
| Blob | A file kept for a household (a photo, an upload, an original), with its content type. A blob store issues its `BlobId`; the id means something only inside one household, and another household's blob reads as absent. |
| Adapter | A class that implements a port, `internal sealed`, inside a data source. |
| Data source | A library under `src/DataSources` that holds the adapters for one kind of outside system (Postgres, a blob store, a model provider). One library per type. |
| Image processor | The port `IImageProcessor`: reads an image's facts and writes upright, resized AVIF or WebP copies. It refuses a file as a result (`ImageRefusal`: not an image, unsupported, too large, damaged), never as an exception. Its adapter is `KungFood.DataSources.Imaging`. |
| Import photo | The picture an imported web page names as its image, copied once in the background through the guarded fetcher and kept privately on the import (original and a 640 px WebP preview) with a state of fetching, kept or failed with a reason. The member chooses at review whether to keep it; saving with it makes it the recipe's photo. It is never shown from the page's address. See [ADR 0034](decisions/0034-the-photo-of-an-imported-recipe.md). |
| Recipe photo | A recipe's one photo, kept beside the recipe and outside its versions: the original in the blob store, sized copies (variants) in AVIF and WebP at 320, 640, 1280 and 1920 px as far as the original reaches, and a blurhash placeholder, made in the background. Its state is Processing, Ready or Failed with a plain reason. It is served only through the API, never from a public address. See [ADR 0033](decisions/0033-recipe-photos.md). |
| Blurhash | A short text (28 characters here) that stands for a blurred copy of a picture; the page paints it behind a photo that has not arrived. Made by `Blurhash` from a 32 px preview and read by the web app's `blurhash.ts`. |
| Variant | An upright copy of a photo, resized so its longest side is at most a given edge and never enlarged, in AVIF or WebP, in sRGB with no metadata. The original is always kept so variants can be regenerated. A recipe photo's variants are named by a fixed token such as `640.avif`. Requested with `ImageVariantRequest`. |
| Contract test | One test class in `KungFood.Testing` that states what every implementation of a port does. The in-memory fake and the real adapter each inherit it. |
| Interactor | A Wolverine handler. A slice has one `<Slice>Handlers` class in `KungFood.Interactors` with one `Handle` overload per command or query. |
| Slice | One area of use cases: its commands and queries in `KungFood.Application/<Slice>/`, its handlers in `KungFood.Interactors/<Slice>/<Slice>Handlers.cs`. |
| Transport | A way in to the core (HTTP API, MCP tool, background job). It maps a request to a command, sends it on the bus and contains no logic. |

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
