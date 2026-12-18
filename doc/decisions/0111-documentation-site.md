# 0111: A documentation site, built with Docusaurus and served by Firebase Hosting

Date: 2026-12-17. Status: accepted. Built by issue 399.

## Context

Kung Food has no public face. Its docs in `doc/` are written for the people and agents changing it: plans, decisions, slice rules. Someone deciding whether to run it, a member connecting their own assistant, or a new contributor needs something shorter, in an order that starts from nothing. The plan is [10-docs-site.md](../plans/10-docs-site.md). A Firebase Hosting site, `kung-food-d68bb`, already exists.

## Decision

1. **Docusaurus 3, in `doc/site`.** Markdown pages, a React home page, local search with no outside service, light and dark themes in the app's palette and fonts, self-hosted from `@fontsource`. The config is TypeScript; TypeScript is 5.9 because the Docusaurus base config uses `baseUrl`, which TypeScript 6 refuses.
2. **Broken links, anchors and images fail the build.**
3. **The site has its own copy, written for a reader new to the project.** It explains and links; the detail stays in its home in `doc/`, linked on GitHub. Facts that change with the code (settings, the API) are generated into the site, not written by hand. The site is the home of the public explanation of the project: its pitch and its guides.
4. **Screenshots are served from `doc/screenshots`** through `staticDirectories`, not copied. The whole folder is published (about 70 MB); Firebase uploads only files that changed. (Added later: see [ADR 0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md).)
5. **Firebase Hosting.** `doc/site/firebase.json` serves `build/` with clean URLs and a year's cache on `/assets/**`, whose names are hashed; pages keep Firebase's default hour.
6. **Three targets build it:** `Docs-Install`, `Docs-Build` (typecheck, then build) and `Docs-Serve`. `All` runs `Docs-Build`.
7. **Its own workflow, `.github/workflows/docs.yml`.** It runs on pull requests and pushes to `main` that touch `doc/site/**`, `doc/screenshots/**` or the workflow, and by hand. (Added later: see [ADR 0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md).) One job runs `./build.ps1 Docs-Build` and uploads the build; `FirebaseExtended/action-hosting-deploy` publishes it. A pull request gets a preview channel `pr-<number>` that expires after 7 days, and a comment with its URL. Without the secret (a fork, or before it is set) the preview is skipped with a notice. `main` and manual runs deploy live and fail without the secret, one at a time and never cancelled.
8. **One secret, `FIREBASE_SERVICE_ACCOUNT_KUNG_FOOD_D68BB`**, a service account key with the Firebase Hosting Admin role. `firebase init hosting:github`, run once by the owner, makes it and stores it in the repository.
9. **No analytics and no cookies.**

## Consequences

1. A page that copies a fact from `doc/` can drift from it. Pages link to the detail instead of repeating it, and the reference parts are generated.
2. A change to the Docs targets in `build/build.cs` does not trigger the docs workflow; `All` still builds the site.
3. Until the secret is set, pull requests build without a preview and a merge to `main` fails its deploy job.
4. The site's address is `kung-food-d68bb.web.app` until a custom domain is attached; `url` in `docusaurus.config.ts` changes with it. (Added later: `kungfood.dev` is attached, issue 425; see decision 5 of the [plan](../plans/10-docs-site.md).)
