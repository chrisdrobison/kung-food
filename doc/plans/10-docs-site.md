# Documentation site

Status: draft for review, 2026-12-17.

## What we are building

A public site for Kung Food at `doc/site`, built with Docusaurus and served by Firebase Hosting (project `kung-food-d68bb`, site `kung-food-d68bb`). It does two jobs:

1. **The pitch.** A landing page that says why Kung Food exists and what it does better than the apps it replaces, and sends people to run it or read the code on GitHub.
2. **The manual.** Docs for three readers: a person self-hosting it, a member connecting their own Claude or ChatGPT, and a contributor.

## Decisions

1. **Docusaurus, latest stable 3.x, TypeScript config.** Markdown and MDX pages, a React landing page, local search, light and dark themes. Node 26, as the web app uses.
2. **Firebase Hosting.** `doc/site/firebase.json` and `.firebaserc` point at `kung-food-d68bb`. Clean URLs, a year's cache on hashed assets; pages keep Firebase's default of an hour.
3. **The site has its own copy, written for outsiders.** Pages are rewritten for a reader new to the project, not copied from `doc/`. To keep this from breaking hard rule 6:
   1. A site page explains and links; the detail stays in its home in `doc/` (an ADR, a slice README, the glossary) and the page links to it on GitHub.
   2. Facts that change with the code are generated, never hand-written: the configuration reference and the API reference.
   3. The site becomes the home of one new kind of fact: the public explanation of the project (pitch, guides). `CLAUDE.md`'s "Where to look" table gains a row for it.
4. **No analytics, no cookies, no consent banner.**
5. **A custom domain, `kungfood.dev`.** Attached in the Firebase console; `url` in `docusaurus.config.ts` is `https://kungfood.dev`. Firebase still serves the site at `kung-food-d68bb.web.app`, with no redirect: `firebase.json` redirects cannot match on the host, and preview channels live under `web.app`. The canonical link and `og:url` Docusaurus writes from `url` name the domain.
6. **Screenshots come from `doc/screenshots`, not copies.** `staticDirectories: ['static', '../screenshots']`, so a feature's PR screenshots can be used on the landing page as they are.
7. **Brand from the app.** The app's `icon.svg`, its primary green `#173f30` (dark theme `#7fcba5`) and cook mode's amber `#ffb020` as the accent. Values read from `src/web/src/theme.css`.
8. **Checks and builds are build targets (hard rule 18).**
   1. `Docs-Install`: `npm ci` in `doc/site`.
   2. `Docs-Build`: typecheck and `docusaurus build`, with broken links and broken anchors as errors.
   3. `Docs-Serve`: the dev server, for local writing.
   4. `Generate-Config`: rewrites the configuration reference (see below).
9. **A separate workflow, `.github/workflows/docs.yml`.** It runs `./build.ps1 Docs-Build`, then deploys the built folder with `FirebaseExtended/action-hosting-deploy`. The deploy is not a check, so rule 18's "no npm lines" holds.

## Landing page

One page, top to bottom:

1. **Hero.** Name, icon, one-line promise ("Every recipe you own, in one place that cooks with you"; final words in the slice). A wide screenshot of the recipe page, swapped for the dark one in dark mode. Buttons: **Run it yourself** (self-hosting guide) and **View on GitHub**. A small "In active development" badge.
2. **Why it exists.** Three short cards from the vision: recipes scattered across apps that do not export, apps that shut down and take your data with them, scaling that gives "0.33 eggs".
3. **What it does.** Six features, each a screenshot and two lines:
   1. Import from anywhere, with a review screen and undo (web pages, PDFs, Word, photos, Paprika).
   2. Scaling that gives measures a cook would use, and scaling from one ingredient.
   3. Your own Claude or ChatGPT drives it through the MCP server.
   4. A week plan with leftovers, and a shopping list that merges, updates live and works offline.
   5. Cook mode: ingredients beside each step, timers, screen kept on.
   6. Households: shared recipes, the foods each eater does not eat, warnings on the plan.
4. **Principles.** A strip of four: AI proposes, people approve. Exact quantities. No lock-in, full export. Desktop and phone both first-class.
5. **Self-host.** Free and open source under the AGPL, your data on your server, a three-step teaser of the guide.
6. **Footer.** GitHub, docs, license, issues.

Phone layout is its own design, not the desktop squeezed. Screenshots are lazy-loaded WebP where the source is PNG.

## Docs

| Section | Pages | Reader |
|---|---|---|
| Introduction | What Kung Food is; status and roadmap (links `08-roadmap.md`); principles; the words it uses (links the glossary) | everyone |
| Self-hosting | Requirements; the images on ghcr.io; Postgres; an S3-compatible blob store; running the migrator; reverse proxy and TLS; the public origin and passkeys; first sign-in; optional Google sign-in; optional model provider; backups and upgrades | self-hoster |
| Configuration | How settings are read (files, environment variables, `__` for `:`); the generated reference; worked examples: choosing a model provider, Google sign-in, a blob store | self-hoster |
| Connect Claude or ChatGPT | Make an access token; add the MCP server in Claude and in ChatGPT; what the tools can do; revoking | member |
| Architecture | The shape (domain, application, interactors, web); vertical slices and the message bus; data sources; the model gateway; the Kitchen quantity engine; the web app; links to the ADR index | contributor |
| Contributing | Setup (.NET 11, Node 26, Docker, Aspire); `build.ps1` and its targets; how a slice goes from issue to PR; a link to the hard rules in `CLAUDE.md`; the AGPL | contributor |
| Testing | The tiers and what goes in each; one behaviour once; goldens and fixtures; acceptance journeys | contributor |
| API reference | `src/web/openapi.json`, rendered with Scalar's Docusaurus plugin (the API already uses Scalar) and read at build time | integrator |

## Configuration reference

Generated from code, like `doc/problems.md`.

1. Every settings class with a `Section` constant (today `PageFetcherOptions`, `BlobStoreOptions`, `ModelsOptions`, the provider options, `ImageProcessingOptions`, `ConfigureOAuthSigningKey` and others) is listed with each property's key, environment variable name, type, default and summary.
2. Settings read by key today rather than through a class (`Passkeys:*`, `DataProtection:KeySecret`, `AppRole:Password`, the public origin, connection strings) move into settings classes first, so there is one source.
3. The AppHost's parameters (`google-client-id`, `models-anthropic-api-key`, and so on) get their own table: they are how a developer sets things locally, not what Production reads.
4. A test, `ConfigurationDocument`, renders the page and fails when the committed file differs; `./build.ps1 Generate-Config` rewrites it. Summaries come from the XML documentation, so `src` projects turn on `GenerateDocumentationFile`.
5. Secrets are marked as secrets, with the minimum length the host enforces.

## The workflow

`.github/workflows/docs.yml`:

1. **Triggers.** Push to `main` and pull requests that touch `doc/site/**`, `doc/screenshots/**`, `src/web/openapi.json` or the workflow; and Run workflow by hand.
2. **Build job.** Checkout, setup Node 26 with the npm cache on `doc/site/package-lock.json`, `./build.ps1 Docs-Build`, upload `doc/site/build`.
3. **Preview job** (pull requests from this repository only; forks have no secrets). Deploys to the channel `pr-<number>`, expiring after 7 days; the action comments the URL on the PR. The remove-preview job deletes the channel when the pull request closes.
4. **Deploy job** (`main` and by hand). Deploys to the `live` channel. `concurrency: docs-live`, never cancelled midway.
5. **Secret.** `FIREBASE_SERVICE_ACCOUNT_KUNG_FOOD_D68BB`, a service account with the Firebase Hosting Admin role. `firebase init hosting:github` in `doc/site` makes it and stores it in the repository.
6. **Permissions.** `contents: read`, `pull-requests: write` (the preview comment), `checks: write`.

## Scenarios

```gherkin
Scenario: A docs change is previewed
  Given a pull request that changes a page in doc/site
  When the docs workflow runs
  Then the site builds with no broken links
  And the pull request gets a comment with a preview URL

Scenario: A merge publishes the site
  Given a docs change merged to main
  When the docs workflow runs
  Then the live site shows the change

Scenario: A broken link stops the build
  Given a page links to a page that does not exist
  When Docs-Build runs
  Then it fails and names the page and the link

Scenario: A new setting must be documented
  Given a developer adds a property to a settings class
  When the architecture tests run
  Then they fail until Generate-Config is run and the reference is committed

Scenario: A visitor on a phone
  Given a 375 px wide screen
  When the landing page opens
  Then every section reads in one column with no sideways scrolling
```

## Phasing

One PR each, in order. Times are for the person or agent doing it.

1. **Skeleton and pipeline** (half a day). Docusaurus in `doc/site`, brand theme, the four build targets except `Generate-Config`, `firebase.json`, `docs.yml`, the secret, a placeholder home page live on `web.app`. The ADR for decisions 1 to 3 and 9. The `CLAUDE.md` row.
2. **Landing page** (1 day). Screenshots of it, wide and phone, light and dark, in the PR.
3. **Introduction, architecture, contributing, testing** (1 day).
4. **Configuration reference** (1 day). Settings classes for the keys read by name, `ConfigurationDocument`, `Generate-Config`, the configuration overview page.
5. **Self-hosting and Connect Claude or ChatGPT** (1 day, more if the guide finds gaps such as a missing compose file).
6. **API reference** (2 hours).
7. **Custom domain** (30 minutes once the name is chosen).

## Open questions

1. Decided (issue 425): the custom domain is `kungfood.dev`.
2. Decided ([ADR 0118](../decisions/0118-a-compose-file-checked-on-every-change.md)): the guide ships `deploy/compose.yaml`, which `./build.ps1 Test-Compose` starts and checks in CI.
3. Should the MCP tool list on the Connect page be generated from the MCP server, as the configuration reference is?
4. A social preview image (Open Graph) for links shared in chat apps: made by hand once, or generated from the hero.
