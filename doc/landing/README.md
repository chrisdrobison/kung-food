# Landing page

The page at https://kungfood.io: what Kung Food is, a Log in button to https://app.kungfood.io, and links to the docs and GitHub. Plain HTML and CSS with no build ([ADR 0197](../decisions/0197-landing-page-is-plain-html.md)).

## Rules

1. Say only what the [documentation site](../site/README.md) says too. Detail belongs there; this page links to it.
2. Colours and fonts come from `src/web/src/theme.css`.
3. Pictures in `public/img` are WebP copies of `doc/screenshots/402-landing-page`. When those change, make the copies again; `share.jpg` is the 1200 × 630 preview for shared links.
4. No scripts, analytics or cookies.
5. A changed font gets a new file name: `/fonts` is cached for a year.

## Run

```bash
cd doc/landing && firebase emulators:start --only hosting
```

A pull request that touches this folder gets a preview URL for 7 days; a merge to `main` publishes it (`.github/workflows/landing.yml`).
