# Documentation site

The public site: the landing page and the docs, built with Docusaurus and served by Firebase Hosting ([ADR 0111](../decisions/0111-documentation-site.md), [plan](../plans/10-docs-site.md)).

## Rules

1. Write for a reader new to the project. Explain, then link to the detail in `doc/` on GitHub; do not copy it.
2. Generated pages are never edited by hand.
3. Screenshots come from `doc/screenshots`, served at `/<issue>-<slug>/<file>.png`. Do not copy them into `static/`.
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
| `firebase.json`, `.firebaserc` | Firebase Hosting: what is served, its cache headers, the project |

A pull request that touches this folder gets a preview URL; a merge to `main` publishes it (`.github/workflows/docs.yml`).
