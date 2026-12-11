# Kung Food

Household recipe management, meal planning, pantry and shopping. .NET 11, PostgreSQL, ports and adapters with vertical slices, MCP server for users' own Claude and ChatGPT.

Status: Phase 0, technical checks passed. Built: sign-in with passkeys and Google, households, eaters, invitations, the blob store, the image processor (not called yet) and a web app shell with a recipe list and recipe view (scale, US and metric) that read the household's recipes from the API and open offline once seen. The recipe aggregate can be created, read, updated and listed through the API, and the web app has a structured recipe editor (groups, typed lines with chips, steps, reordering by mouse, touch and keyboard, pasting a block of ingredients with undo; steps can link ingredient lines with `@`), and every save is kept as a version with a readable history and a restore (online only). An import can be started from a web address, keeps a snapshot of the page and ends in a draft read from the page's structured data with its ingredient lines parsed, and the web app has the import screen (a web address or pasted text, read by headings when no model is set): paste an address, watch its progress, review the draft beside the page, correct the lines the parser was unsure of and save it as a recipe that records where it came from, and any recipe can be deleted (its versions and, for an imported one, the saved page go too; the import stays as a record), and a draft that looks like a recipe the household already has says so before review, and the page's own photo is copied privately in the background and offered at review as the recipe's photo (never hot-linked). An uploaded file is read as text when it has any, and a scan, a photo or a Word file of pictures is read by a vision model, marked as AI's in full and saved only after the member confirms it. A PDF with a text layer or a Word `.docx` file holding one recipe can be uploaded on the import screen: its text is taken out with code and read like pasted text, and the recipe says "Imported from the file". When a page lacks a title, ingredients or steps, or a line defeats the parser, a model fills only the gaps (checked against the page) and the member must confirm what it gave before saving. A file or pasted text that holds several recipes is split by code, the member ticks which to import, each becomes an import of its own, and the import screen lists the household's unfinished imports (waiting, being read, ready to review, failed) with a way to discard them. A recipe has one photo, added from the phone or computer, made into AVIF and WebP sizes with a blurhash placeholder in the background, shown on the recipe and as a thumbnail in the list, and served only through the API (replace and remove included; kept beside the recipe, outside its versions, and not kept offline). A recipe keeps a yield, prep, cook and total times and notes (read from an import, edited by hand, kept in every version), and a recipe with a yield amount scales by servings as well as by factor. A box above the recipe list searches the household's recipes by title, ingredient lines, notes and steps, forgiving typos, accents and word forms, ranked best first with the part that matched shown (Postgres full-text and trigrams only; offline it searches the recipes kept on the device). A recipe has tags (up to 20, added in the editor with suggestions from the household's tags, followed from the recipe, used to filter the list and found by search; an import offers its page's keywords, category and cuisine as tags to keep or remove). A recipe with steps opens in cook mode (`/recipes/:id/cook`): a full-screen night-themed layout with one step at a time in large type, that step's linked ingredients at the scale and units chosen on the recipe, Back and Next (also keys and swipe), the whole ingredient list with check-offs, the screen kept on, the place kept for the session and in the address, and it opens offline for a recipe already opened on the device. Times in a step ("30 minutes", "8 to 10 minutes") are found by code and start timers: several run at once, shown on every step with time left, pause, +1 min and cancel, kept for the session, with a sound and a vibration when one ends (no alert when the app is closed). A household has cookbooks: named, ordered collections of its recipes, made and filled from the cookbooks pages (in the left navigation on a wide screen, reached from the recipe list on a phone) or the recipe page, reordered by mouse, touch or keyboard, online only. A recipe has a cook log: "I cooked this" (on the recipe page and on the last step of cook mode) records a date, an exact scale, a note and a verdict per eater (loved, liked, tolerated, refused), and the recipe shows when it was last cooked, how often and each eater's latest verdict, with the entries to change or delete (online only; the recipe list shows when each was last cooked). A recipe downloads as schema.org JSON-LD from its page, and the account page downloads the household as a streamed zip of every recipe, kept version, photo and cookbook with a manifest. The zip made by Download everything can be brought back in from `/account` (Your data): a background restore adds its recipes, photos and cookbooks to the household under new ids, skips a recipe whose title and content are already there, names any file it could not read and shows a summary that is kept. A catalogue of known foods with other names (a checked-in seed of over 600, loaded by the migrator) is matched to ingredient lines by code when a recipe is read, never stored on it, and a search by any name of a food finds the recipe and shows the line. A catalogue of known foods with other names is matched to ingredient lines when a recipe is read and used by search, and 257 of its foods carry what a cup, a spoon or one of them weighs, taken from USDA SR Legacy by `tools/food-weights`, so a recipe read gives each line it can an estimated weight in grams (the web app does not show it yet). A recipe's ingredients can be shown by weight: the unit control offers US, Metric and Weight (kept like the others, and cook mode follows it), and Weight shows grams for a stated weight and for each line the API gave an estimated weight (USDA averages, scaled exactly by the recipe's scale and marked `~`, said in words to a screen reader, with one note under the list), while a volume under a tablespoon and a line that cannot be weighed show as in Metric. A household has one shopping list, filled from the recipe page (at the scale chosen, with lines ticked off) and by hand: lines of the same catalogue food merge into one item that keeps each recipe's share, amounts add exactly or give one estimated total in grams, and items are checked off, deleted or cleared, grouped by aisle on `/shopping`, and a change one member makes shows on the household's other devices within seconds through SignalR, which sends only a notice with the list's version after which each device reads the list again. A household has a week plan per week (starting Monday) that can be filled by hand on `/plan` from the recipe search or "Plan this" on a recipe, with eating out, scale, eaters and a note, moved by mouse, touch and keyboard, online only, and the recipes of a week go on the shopping list in one step from `/plan` (each recipe once at the sum of its meals' scales, one change, one notice; the week says when it was added). A meal can be leftovers of an earlier recipe meal of the same week (from "Add a meal" or "Plan leftovers" on the meal), kept after their source, with the source's scale offered at twice or as it is, and removed with it after a question. The list also works offline: the device keeps its last copy, and ticks, items added by hand and deletes made with no connection show at once, wait in an ordered queue on the device and are sent when the connection returns (an added item carries an id made on the device, so sending it twice adds it once; adding a recipe, removing its share and clearing checked stay online only). A planned recipe meal whose day has come asks "How did it go?" on `/plan`: Record it opens the cook form filled in from the meal and saves an entry that remembers the meal, Did not cook it marks the meal not cooked (undoable), the row then shows Cooked with each eater's verdict or Not cooked, and the top of the current week says how many meals wait in this week and the last (online only). On `/plan`, "Suggest meals" picks a recipe, with up to two alternates and short reasons, for each ticked empty day from today on, by code only from each eater's latest verdict, how long since it was cooked and what last week held (never a recipe already planned that week); the member can swap in an alternate, leave a day out, ask for others, and add the picks as ordinary meals in one change, and nothing is saved before that (online only). Each eater can have foods they do not eat (a catalogue food, as an allergy or avoided; up to 50, set on `/account`), a recipe names any line matched to one of them above its ingredients, and Suggest meals leaves such recipes out and says how many it left out; it checks only the ingredient lines the catalogue recognises and says so. On `/account`, "People who eat here" adds, renames and removes eaters with no login, such as a child, and lists members, who cannot be changed there; a change shows at once in the foods section too. What Phase 0 still lacks is listed in `doc/plans/08-roadmap.md`.

## Where to look

Read only what the task needs.

| Need | Read |
|---|---|
| What a feature should do | `doc/plans/README.md`, then the one plan it points to |
| How the system is put together | `doc/architecture/README.md` |
| Why a choice was made | `doc/decisions/` (ADRs), then `doc/research/` for evidence |
| What a term means | `doc/GLOSSARY.md` |
| A module's rules | the `README.md` in that module's folder (`tests/README.md` for the test tiers) |
| Which project references which | `doc/architecture/projects.md` |

`doc/research/` files are long. Search them; do not load them whole.

## Hard rules

1. Dependencies point inward: Domain ← Application and Repositories ← Interactors ← Web. A data source (`src/DataSources`) implements Repositories and never references Application or Interactors. Transports send commands and queries through the Wolverine message bus and contain no logic.
2. Test behaviour, not code. Write the failing spec first, against a use case or the public domain API. No tests of private methods.
3. AI proposes, people approve. AI output is saved only as a Proposal the user accepts. AI never does quantity arithmetic.
4. Stored quantities are exact. Rounding happens at display time.
5. Every query and command is scoped to a household.
6. Update `doc/architecture/` and the relevant plan in the same change that makes them stale.
7. Aspire runs everything. Start the system with the AppHost, never by hand. Any new dependency is declared in the AppHost. Tests that need infrastructure start it through `Aspire.Hosting.Testing`.
8. The C# Kitchen engine is the authority for quantity maths. The TypeScript port in the web app must pass the same shared golden fixtures; change the fixtures first.
9. Feature code in the web app imports our `ui/` wrappers, never Nuxt UI directly.
10. Plans go in `doc/plans/`. Decisions go in `doc/decisions/`, one per file.
11. One type per C# file, named after the type. Commands, queries and DTOs get their own files, separate from their handlers.
12. One `[WolverineHandler]` class per slice, `<Slice>Handlers` in `KungFood.Interactors/<Slice>/`, with one `Handle` overload per message. Commands and queries live in `KungFood.Application/<Slice>/`.
13. Ports live in `KungFood.Repositories`, interfaces only, one per file. Adapters are `internal sealed` classes in a data source. A data source's entities are named for the thing (`Account`), with no `Row` or `Entity` suffix.
14. One library per data source type under `src/DataSources/KungFood.DataSources.<Type>` (Postgres, a blob store, a model provider). It registers itself with an `AddKungFood<Type>(this IHostApplicationBuilder ...)` method.
15. HTTP endpoints are controllers; every action declares its responses with `ActionResult<T>` and `[ProducesResponseType<T>]`; the OpenAPI golden file (`src/web/openapi.json`) is updated in the same change.
16. Access checks at the HTTP edge are ASP.NET Core authorization policies, named by a constant and applied with `[Authorize(Policy = ...)]`. A policy's handler asks through the message bus; the decision stays in an interactor. Every action names a policy or `[AllowAnonymous]`. No hand-written access checks in controller actions.
17. The root of `src/KungFood.Web` holds `Program.cs` and `AssemblyInfo.cs` only. Every other file goes in a folder named for what it holds (`Mapping/`, `Problems/`, `Hosting/`, `Auth/`, `Controllers/`).
18. A check exists once, as a target in `build/build.cs`. CI jobs and local runs both call it through `build.ps1`; a new check is a new target, then a CI job that names it. No `dotnet test`, `dotnet build` or `npm run` lines in `.github/workflows/`.

## Commands

From the repository root. Every check is a target of the Cake build in `build/build.cs`, run through `build.ps1`. CI runs the same targets, so run a check this way, not with a hand-typed `dotnet test` or `npm` line. Docker must be running for `Run`, `Test-Integration` and `Test-Acceptance`.

```
./build.ps1 --description      # list every target
./build.ps1                    # Default: Build, every tier without Docker, the web checks
./build.ps1 Build              # keep at 0 warnings; formats C# with CSharpier (--configuration Release fails on unformatted code instead)
./build.ps1 Run                # start the system with the AppHost
./build.ps1 Test-Architecture  # layout rules
./build.ps1 Test-Kitchen       # quantity maths, golden tables, food weighing rules
./build.ps1 Test-FoodWeights   # USDA weights script on an invented USDA-shaped folder
./build.ps1 Test-Specs         # use cases, in-memory fakes
./build.ps1 Test-Imaging       # image processor on real photos
./build.ps1 Test-PageFetcher   # page fetcher guards against a local server
./build.ps1 Test-RecipePages   # recipe page reader on saved pages
./build.ps1 Test-Documents     # PDF and Word text reader on files the tests build
./build.ps1 Test-Models        # model gateway and providers against stand-ins, no model call
./build.ps1 Test-Web           # API host in process; --update-golden rewrites src/web/openapi.json (fails once on purpose)
./build.ps1 Test-Fast          # all of the tiers above
./build.ps1 Web-Checks         # npm ci, lint, typecheck, build, the check:* scripts and Vitest in src/web
./build.ps1 Generate-Api       # regenerate the API client after an API change
./build.ps1 Test-Integration   # real Postgres and blob store; Docker, and no system running
./build.ps1 Install-Browser    # once: Chromium for the acceptance tier
./build.ps1 Test-Acceptance    # Gherkin journeys in a browser; Docker, ACCEPTANCE_HEADED=1 shows it
./build.ps1 Test-Docker        # Integration, then Acceptance
./build.ps1 All                # everything CI runs
dotnet ef migrations add <Name> --project src/DataSources/KungFood.DataSources.Postgres --startup-project src/KungFood.Migrator --output-dir Migrations
dotnet run --project tools/food-weights -- <usda folder>  # rewrite food-weights.json from USDA SR Legacy files (not in the repo; see tools/food-weights/README.md)
```

`Test-Models` and `Test-Web` hide the machine's AWS credentials themselves. `Test-Integration` and `Test-Acceptance` refuse to start beside a running AppHost system; run them one at a time.

## Working with models

Use cheaper models as sub-agents for research, bulk reading, drafting from a clear brief, mechanical edits and test runs. Keep architecture, synthesis and final review on the main model.

## Stack

.NET 11, C# 15, Aspire, EF Core 11 + Npgsql, Wolverine, TUnit, Playwright, Reqnroll, ASP.NET Core controllers with OpenAPI (`Microsoft.AspNetCore.OpenApi`) and Scalar. Frontend: Vue 3 + TypeScript + Vite, Nuxt UI 4 (Tailwind CSS v4), Pinia, SignalR (in-memory, one instance; `@microsoft/signalr` in the browser), vite-plugin-pwa, Vitest.
