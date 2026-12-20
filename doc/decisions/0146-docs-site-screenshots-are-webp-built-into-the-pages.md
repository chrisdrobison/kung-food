# 0146: The documentation site's screenshots are lossless WebP, built into the pages once

Date: 2026-12-20. Status: accepted.

## Context

[ADR 0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md) copies the screenshots the pages name into `doc/site/screenshots/` and serves that folder as a static folder. A build was 16 MB, and 6.5 MB of it was screenshots:

1. The 41 PNGs are saved as the browser took them, 200 to 320 KB each, 5.0 MB together.
2. A Markdown page that names `/<issue>-<slug>/<file>.png` makes Docusaurus emit a hashed copy in `assets/images/`, and the static folder still publishes the original, which nothing loads. The 17 screenshots the admin pages show were published twice, 1.5 MB more.

The plan ([10](../plans/10-docs-site.md)) already asked for WebP where the source is PNG.

## Decision

1. **Pages name `@site/screenshots/<issue>-<slug>/<file>.webp`.** Markdown links an image with that path; the home page passes `require('@site/screenshots/...webp').default`. `doc/screenshots` keeps the PNGs the pull requests show.
2. **The copy script writes a lossless WebP** of the file of the same name in `doc/screenshots` (PNG, JPEG or WebP), with `sharp`, a dev dependency of the site. Lossless is 1.8 MB for the 41 files; lossy at quality 80 is 1.6 MB and blurs the small text of a screen.
3. **`screenshots/` is no longer a static folder.** Docusaurus emits each screenshot once, hashed, in `assets/images/`, served with the year-long immutable cache `firebase.json` gives `/assets/**`.
4. **A screenshot named any other way fails the build**, as a missing one does. A path that webpack cannot resolve fails it too, so a TSX string can no longer point at a file that is not there.
5. **The script converts only what changed**: it skips a WebP newer than its source and removes the ones no page names.

## Consequences

1. Screenshots are 1.8 MB of a build instead of 6.5 MB.
2. A replaced screenshot gets a new hashed URL, so the year-long cache never serves an old one.
3. A new page names `.webp` though the file in `doc/screenshots` is `.png`; the build's message says how to name it.
