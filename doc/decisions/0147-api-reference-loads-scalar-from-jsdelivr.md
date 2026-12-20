# 0147: The API reference loads Scalar's bundle from jsDelivr, at a pinned version

Date: 2026-12-20. Status: accepted.

## Context

[ADR 0121](0121-api-reference-serves-scalar-and-the-document-itself.md) copies Scalar's 4.9 MB standalone bundle from `node_modules` into the site, so the page does not change with no commit and no visitor's browser calls a third party. That one file was a third of every build and every preview, and its name carries no hash, so Firebase serves it with an hour's cache. Its version only moved when `@scalar/api-reference` was upgraded by hand.

## Decision

1. **The plugin's `cdn` option is `https://cdn.jsdelivr.net/npm/@scalar/api-reference@<version>/dist/browser/standalone.js`**, with the version a constant in `docusaurus.config.ts`. A pinned npm version on jsDelivr does not change, so the page still changes only with a commit.
2. **`@scalar/api-reference` is no longer a dependency of the site**, and `scripts/prepare-api-reference.mjs` writes only the OpenAPI document. The rest of ADR 0121 holds: the document is a file of the site, and the page only reads.

## Consequences

1. A build no longer carries the bundle; `/api` loads it from jsDelivr, which caches a pinned version for a year.
2. A visitor who opens `/api` makes a request to jsDelivr. Every other page still calls no third party.
3. If jsDelivr is down, `/api` does not render; the rest of the site is unaffected.
4. Upgrading Scalar is a change to the constant, seen in review and in the PR preview, beside `@scalar/docusaurus` in `package.json`.
