# Documentation site

The public site: the landing page and the docs, built with Docusaurus and served by Firebase Hosting ([ADR 0111](../decisions/0111-documentation-site.md), [plan](../plans/10-docs-site.md)).

## Rules

1. Write for a reader new to the project. Explain, then link to the detail in `doc/` on GitHub; do not copy it.
2. Generated pages are never edited by hand. `docs/configuration/reference.md` is written by `./build.ps1 Generate-Config` from the settings classes. The API reference at `/api` is rendered by Scalar from `src/web/openapi.json` at every build; its intro is in `scripts/prepare-api-reference.mjs` ([ADR 0121](../decisions/0121-api-reference-serves-scalar-and-the-document-itself.md)).
3. Screenshots come from `doc/screenshots`: name one as `/<issue>-<slug>/<file>.png` in a page and the build copies it ([ADR 0114](../decisions/0114-docs-site-publishes-only-the-screenshots-it-uses.md)). Do not copy them into `static/`. Restart `Docs-Serve` after naming a new one.
4. Diagrams are Mermaid, with no colours of their own: `custom.css` gives them the palette for both themes.
5. Build and serve through `build.ps1`: `./build.ps1 Docs-Build`, `./build.ps1 Docs-Serve`.

## Layout

| Path | Holds |
|---|---|
| `docs/` | The docs pages; `sidebars.ts` orders them |
| `src/pages/` | The home page |
| `src/components/` | Parts of the home page, such as `Screenshot`, which swaps in a screenshot's dark and phone versions |
| `src/css/custom.css` | The palette and fonts, from `src/web/src/theme.css` |
| `static/` | The logo and other files served as they are |
| `scripts/copy-screenshots.mjs` | Copies the screenshots the pages name into `screenshots/` (generated, not committed) before a build or dev server |
| `scripts/prepare-api-reference.mjs` | Writes the API document and Scalar's bundle into `vendor/` (generated, not committed) for the API reference |
| `firebase.json`, `.firebaserc` | Firebase Hosting: what is served, its cache headers, the project |

A pull request that touches this folder or `src/web/openapi.json` gets a preview URL; a merge to `main` publishes it at https://kungfood.dev (`.github/workflows/docs.yml`).
