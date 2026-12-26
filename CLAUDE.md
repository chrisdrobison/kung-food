# Kung Food

Household recipe management, meal planning, pantry and shopping. .NET 11, PostgreSQL, ports and adapters with vertical slices, MCP server for users' own Claude and ChatGPT.

Status: roadmap Phases 0 and 1 are built except what the roadmap marks as not built (notably the Google Drive and Paprika importers); each Phase 2 item has a first version; Phase 3 is not started. Slices: sign-in, households and eaters, invitations, recipes and versions, import, photos, search and tags, cookbooks, cook mode, cook log, export and restore, food catalogue and weights, shopping list, week plan, calendar feed, MCP server and access tokens. Status and what is not built live in `doc/plans/08-roadmap.md`.

## Where to look

Read only what the task needs.

| Need | Read |
|---|---|
| What is built, and what is not | `doc/plans/08-roadmap.md` |
| What a feature should do | `doc/plans/README.md`, then the one plan it points to |
| How the system is put together | `doc/architecture/README.md` |
| The rules for changing a slice | `src/KungFood.Interactors/<Slice>/README.md` |
| A project's rules | the `README.md` in that project's folder (`tests/README.md` for the test tiers) |
| Where the app's reference data comes from | `src/KungFood.Domain/Data/README.md` |
| Why a choice was made | `doc/decisions/README.md` (the index of decisions), then the one ADR; `doc/research/` for evidence |
| What a term means | `doc/GLOSSARY.md` |
| The public explanation of the project (pitch, guides) | `doc/site/README.md`, then the page in `doc/site/docs` |
| Which project references which | `doc/architecture/projects.md` |

`doc/research/` files are long. Search them; do not load them whole.

## Hard rules

1. Dependencies point inward: Domain ← Application and Repositories ← Interactors ← Web. A data source (`src/DataSources`) implements Repositories and never references Application or Interactors. Transports send commands and queries through the Wolverine message bus and contain no logic.
2. Test behaviour, not code, and each behaviour once. A pure rule: a test calling the domain's public API. A use case: the real handlers on real Postgres. The HTTP edge: one test per endpoint and mapping, never a domain rule again. Write the failing test first. No tests of private methods. No fakes of our own repositories (`tests/README.md` says where each kind goes).
3. AI proposes, people approve. AI output is saved only as a Proposal the user accepts. AI never does quantity arithmetic.
4. Stored quantities are exact. Rounding happens at display time.
5. Every query and command is scoped to a household.
6. One home per kind of fact, and a change updates only that home. What is built or not built: its item in `doc/plans/08-roadmap.md`. Why a choice was made: one ADR in `doc/decisions/`. A rule for changing a slice: that slice's `README.md` beside its handlers (a project-wide rule: that project's `README.md`). A term: `doc/GLOSSARY.md`. A refusal: `Problems.cs`, which the problems list must match. `CLAUDE.md` and `doc/architecture/README.md` change only when a hard rule or the system's shape (a project, a layer, a mechanism every slice uses) changes, never per slice.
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

From the repository root. Every check is a target in `build/build.cs`, run through `build.ps1`, as CI does; never a hand-typed `dotnet test` or `npm` line. Docker must be running for `Run`, `Test-Integration` and `Test-Acceptance`.

```
./build.ps1 --description      # list every target
./build.ps1                    # Default: Build, every tier without Docker, the web checks
./build.ps1 Build              # keep at 0 warnings; formats C# with CSharpier (--configuration Release fails on unformatted code instead)
./build.ps1 Run                # start the system with the AppHost
./build.ps1 Test-Architecture  # layout rules
./build.ps1 Test-Kitchen       # quantity maths, golden tables, food weighing rules
./build.ps1 Test-FoodWeights   # USDA weights script on an invented USDA-shaped folder
./build.ps1 Test-Specs         # pure rules of the domain, no host
./build.ps1 Test-Imaging       # image processor on real photos
./build.ps1 Test-PageFetcher   # page fetcher guards against a local server
./build.ps1 Test-RecipePages   # recipe page reader on saved pages
./build.ps1 Test-YtDlp         # YouTube video reader against a stand-in for yt-dlp
./build.ps1 Test-Documents     # PDF, Word and Paprika readers on files the tests build
./build.ps1 Test-Models        # model gateway and providers against stand-ins, no model call
./build.ps1 Test-Web           # API host in process; --update-golden rewrites src/web/openapi.json (fails once on purpose)
./build.ps1 Test-Fast          # all of the tiers above
./build.ps1 Web-Checks         # npm ci, lint, typecheck, build, the check:* scripts and Vitest in src/web
./build.ps1 Generate-Api       # regenerate the API client after an API change
./build.ps1 Generate-Code      # write the Wolverine handler code Production starts from (src/KungFood.Web/Internal/Generated, not committed)
./build.ps1 Publish-Web        # Generate-Code, then publish the API with the web app to artifacts/web
./build.ps1 Publish-Images     # Generate-Code, then the API and migrator images tagged yyyy.MM.dd.N; --registry and --repository-prefix push them
./build.ps1 Publish-Chart      # package deploy/helm/kung-food for the images of --tag into artifacts/chart; --registry and --repository-prefix push it; Helm
./build.ps1 Publish-Release    # create the GitHub release of --tag, naming the images and chart pushed with the same --registry and --repository-prefix; GitHub CLI
./build.ps1 Docs-Build         # typecheck and build the documentation site in doc/site; broken links fail it
./build.ps1 Docs-Serve         # the documentation site's dev server
./build.ps1 Generate-Problems  # rewrite doc/problems.md from src/KungFood.Web/Problems/Problems.cs after a problem changes
./build.ps1 Download-Data      # fetch the external downloads in src/KungFood.Domain/Data/downloads.json into artifacts/downloads (hash-checked, skipped when present)
./build.ps1 Generate-FoodData  # Download-Data, then rewrite food-weights.json and food-nutrients.json from the USDA SR Legacy files
./build.ps1 Generate-Config    # rewrite doc/site/docs/configuration/reference.md from the settings classes and the AppHost after a setting changes
./build.ps1 Test-Integration   # real Postgres and blob store; Docker, and no system running
./build.ps1 Install-Browser    # once: Chromium for the acceptance tier
./build.ps1 Test-Acceptance    # Gherkin journeys in a browser; Docker, ACCEPTANCE_HEADED=1 shows it
./build.ps1 Test-Docker        # Integration, then Acceptance
./build.ps1 Test-Compose       # build the images, start deploy/compose.yaml with them, check the API; Docker
./build.ps1 Test-Chart         # build the images, install deploy/helm/kung-food with them on a k3s container, check the API; Docker and Helm
./build.ps1 All                # everything CI runs
dotnet ef migrations add <Name> --project src/DataSources/KungFood.DataSources.Postgres --startup-project src/KungFood.Migrator --output-dir Migrations
```

`Test-Models` and `Test-Web` hide the machine's AWS credentials themselves. `Test-Integration` and `Test-Acceptance` refuse to start beside a running AppHost system; run them one at a time.

## Working with models

Use cheaper models as sub-agents for research, bulk reading, drafting from a clear brief, mechanical edits and test runs. Keep architecture, synthesis and final review on the main model.

## Stack

.NET 11, C# 15, Aspire, EF Core 11 + Npgsql, Wolverine, TUnit, Playwright, Reqnroll, ASP.NET Core controllers with OpenAPI (`Microsoft.AspNetCore.OpenApi`) and Scalar. Frontend: Vue 3 + TypeScript + Vite, Nuxt UI 4 (Tailwind CSS v4), Pinia, SignalR (in-memory, one instance; `@microsoft/signalr` in the browser), vite-plugin-pwa, Vitest.
