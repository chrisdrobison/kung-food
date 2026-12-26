# 0197: The landing page at kungfood.io is plain HTML on its own Firebase site

Date: 2026-12-25. Status: accepted.

## Context

The documentation site is at `kungfood.dev` ([ADR 0111](0111-documentation-site.md)) and the hosted app at `app.kungfood.io`. `kungfood.io` itself showed nothing. It needs one page that explains the project to someone who may never run a server, and lets a member log in. The Firebase Hosting site `kung-food-io` already exists in the same project as the docs, with the domain attached.

## Decision

1. **One HTML file and one stylesheet in `doc/landing/public`, with no build.** One page does not need Docusaurus or npm packages.
2. **Not a page of the documentation site.** That site is served whole at `kungfood.dev`; a second domain on it would publish the docs twice.
3. **Screenshots are committed as small WebP copies.** This departs from [ADR 0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md) for six pictures and a share image, because converting them at deploy would need a build.
4. **Its own workflow, `landing.yml`,** with the docs' service account, which covers every Hosting site of the project. `firebase.json` names the site. A preview is left to expire after 7 days rather than removed when the pull request closes.
5. **Light theme only.**
6. **A change to only the landing page runs no tests,** on a pull request or on `main`: `ci.yml` leaves out `doc/landing/` and `landing.yml`. No test reads them.

## Consequences

1. When the app's look changes, the copies are made again by hand.
2. Nothing checks the page's links.
