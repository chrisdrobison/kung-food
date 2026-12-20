# 0121: The API reference serves Scalar and the OpenAPI document from the site

Date: 2026-12-18. Status: accepted. Built by issue 423. Serving the bundle from the site was replaced by loading it from jsDelivr at a pinned version ([ADR 0147](0147-api-reference-loads-scalar-from-jsdelivr.md)).

## Context

The plan ([10](../plans/10-docs-site.md)) renders `src/web/openapi.json` on the docs site with Scalar's Docusaurus plugin, read at build time. Two of the plugin's defaults do not fit the site:

1. It loads Scalar's 4.9 MB standalone bundle from jsDelivr at its latest version. The page would change, or break, with no commit here, and every visitor's browser would call a third party, which the site otherwise never does ([ADR 0111](0111-documentation-site.md)).
2. A document passed as `content` becomes a route prop, which Docusaurus puts in `main.js`. The 365 KB document would load on every page of the site, not only the reference.

## Decision

1. **The bundle comes from `node_modules`.** `@scalar/api-reference` is a dependency pinned to an exact version beside `@scalar/docusaurus`, and `scripts/prepare-api-reference.mjs` copies its `dist/browser/standalone.js` to `vendor/scalar/standalone.js` before every build and dev server, as the screenshots are copied ([ADR 0114](0114-docs-site-publishes-only-the-screenshots-it-uses.md)). The plugin's `cdn` option points at it.
2. **The document is a file of the site.** The same script reads the golden file and writes `vendor/openapi.json` with the page's intro as `info.description` and `https://recipes.example.com` as an example server. The plugin's `url` option points at it, so only `/api` fetches it, and its "Download OpenAPI Document" link serves it. `vendor/` is a static folder, generated and ignored by git.
3. **Reading only.** There is no public server to send requests to, so "Test Request", the API client, the "open in AI" links, the agent, MCP and telemetry are off.
4. **The docs workflow runs on `src/web/openapi.json`**, so a change to the API republishes the reference.

## Consequences

1. Upgrading Scalar is a change to `package.json` and the lockfile, seen in review and in the PR preview.
2. The bundle is served with Firebase's default cache of an hour, not a year: its name has no hash. It is 1.4 MB gzipped, loaded only on `/api`.
3. The site's search does not index the reference: Scalar renders it in the browser.
