# 0114: The documentation site publishes only the screenshots it uses

Date: 2026-12-18. Status: accepted. Built by issue 408. The static `screenshots/` folder was replaced by WebP files built into the pages ([ADR 0146](0146-docs-site-screenshots-are-webp-built-into-the-pages.md)).

## Context

[ADR 0111](0111-documentation-site.md) served all of `doc/screenshots` as a static folder, so every deploy published 77 MB though the landing page uses 24 images. Firebase Hosting keeps each version, and after seven deploys its storage was 337 MB. The docs workflow also ran on any change to `doc/screenshots/**`, so a feature pull request that added screenshots deployed a docs preview.

## Decision

1. **A script copies the screenshots the pages name.** `doc/site/scripts/copy-screenshots.mjs` reads `doc/site/src` and `doc/site/docs` for paths of the form `/<issue>-<slug>/<file>` with an image extension, and copies those files from `doc/screenshots` into `doc/site/screenshots/`. That folder is generated, ignored by git, and is the static folder in place of `../screenshots`, so the URLs do not change.
2. **It runs before every build and dev server** as npm's `prebuild` and `prestart`, so `Docs-Build` and `Docs-Serve` run it with no change to `build/build.cs`.
3. **A named screenshot that does not exist fails the build**, naming the page and the path. Docusaurus checks image paths in Markdown but not strings in TSX.
4. **The docs workflow no longer runs on `doc/screenshots/**`.** A page that starts using a screenshot changes a file in `doc/site`, which runs it.

## Consequences

1. A build is about 5 MB instead of 71 MB.
2. A dev server started before a page names a new screenshot does not serve it until it is started again.
3. A screenshot replaced in `doc/screenshots` under the same name reaches the site at the next deploy of `doc/site`.
4. Old versions already stored stay until Firebase's version retention, a console setting, removes them.
