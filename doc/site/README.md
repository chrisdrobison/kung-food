# Documentation site

The public site: the landing page and the docs, built with Docusaurus and served by Firebase Hosting ([ADR 0111](../decisions/0111-documentation-site.md), [plan](../plans/10-docs-site.md)).

## Rules

1. Write for a reader new to the project. Explain, then link to the detail in `doc/` on GitHub; do not copy it.
2. Generated pages are never edited by hand. `docs/configuration/reference.md` is written by `./build.ps1 Generate-Config` from the settings classes. The API reference at `/api` is rendered by Scalar from `src/web/openapi.json` at every build; its intro is in `scripts/prepare-api-reference.mjs` ([ADR 0121](../decisions/0121-api-reference-serves-scalar-and-the-document-itself.md)), and Scalar's bundle comes from jsDelivr at the version `docusaurus.config.ts` pins ([ADR 0147](../decisions/0147-api-reference-loads-scalar-from-jsdelivr.md)).
3. Screenshots come from `doc/screenshots`: name one as `@site/screenshots/<issue>-<slug>/<file>.webp` in a page (in TSX, `require('@site/screenshots/...webp').default`) and the build makes a WebP of it ([ADR 0114](../decisions/0114-docs-site-publishes-only-the-screenshots-it-uses.md), [ADR 0146](../decisions/0146-docs-site-screenshots-are-webp-built-into-the-pages.md)). Do not copy them into `static/`. Restart `Docs-Serve` after naming a new one.
4. Diagrams are Mermaid, with no colours of their own: `custom.css` gives them the palette for both themes.
5. Build and serve through `build.ps1`: `./build.ps1 Docs-Build`, `./build.ps1 Docs-Serve`.

## Writing

The reader is an engineer. Write as a technical writer would for a project like Docker's or PostgreSQL's docs.

1. Headings are conventional nouns a reader scans for: Requirements, Components, Installation, Terminology, Next steps, Revoking access. No coined phrases ("The parts, one by one", "Two ways in", "Stop it").
2. Use the standard term: migrations, fake, endpoint, idempotent, TLS termination, 404. Don't paraphrase it into "plain words".
3. No commentary about the page or its sources: not "This page gets you from…", "In short:", "the exact text is…", "generated from the code".
4. Don't explain what a well-known tool is for, or narrate UI mechanics an engineer can see (pagination buttons, case-insensitive search, confirmation dialogs). State behaviour that isn't obvious, once.
5. Say what is untested once per page, in a caution admonition or a short clause, not in every section.
6. Rules written for AI coding agents (`CLAUDE.md`) are linked, not restated.
7. No links to ADRs. State the behaviour the reader needs; why it was chosen stays in `doc/decisions/`.

## Layout

| Path | Holds |
|---|---|
| `docs/` | The docs pages; `sidebars.ts` orders them |
| `src/pages/` | The home page |
| `src/components/` | Parts of the home page, such as `Screenshot`, which swaps in a screenshot's dark and phone versions |
| `src/css/custom.css` | The palette and fonts, from `src/web/src/theme.css` |
| `static/` | The logo and other files served as they are |
| `scripts/copy-screenshots.mjs` | Writes a WebP of each screenshot the pages name into `screenshots/` (generated, not committed) before a build or dev server |
| `scripts/prepare-api-reference.mjs` | Writes the API document into `vendor/` (generated, not committed) for the API reference |
| `firebase.json`, `.firebaserc` | Firebase Hosting: what is served, its cache headers, the project |

A pull request that touches this folder or `src/web/openapi.json` gets a preview URL until it closes; a merge to `main` publishes it at https://kungfood.dev (`.github/workflows/docs.yml`).
