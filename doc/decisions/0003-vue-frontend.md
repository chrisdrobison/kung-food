# 0003: Vue for the frontend

Date: 2026-12-06. Status: accepted. Decided by the owner.

## Context

The first draft recommended Blazor behind a spike, mainly so the C# measurement engine could run unchanged in the browser. The owner dislikes the available Blazor widget libraries and is content to use a good library in Angular or Vue. We researched the UI ecosystems of all three and built the same three screens in each. Evidence: [research 06](../research/06-ui-libraries-blazor.md), [07](../research/07-ui-libraries-angular.md), [08](../research/08-ui-libraries-vue.md), and the [spike results](../research/09-frontend-spike-results.md).

## Decision

Vue 3 with TypeScript as a plain Vite single-page app, Nuxt UI 4 as the component library, vite-plugin-pwa for offline.

## Why

1. Offline is central to the app, and Vue's PWA tooling is the strongest of the three. Angular's service worker is in security-fixes-only mode with no background sync.
2. Nuxt UI is free, built on Tailwind tokens so our palette is configuration, and includes most components we need (drawer, command palette, calendar, file upload, validated forms).
3. In the spike Vue passed every check the independent script ran, including touch drag 5 of 5 and offline cold start, and was usable in 1.4 seconds on an emulated slow phone on first visit.
4. Blazor's first visit on the same emulated connection took about 11 seconds by its builder's measurement, because of a 1.9 MB download even after runtime relinking. It passed every other criterion.
5. Blazor's widget libraries graded lowest for a custom-branded look.
6. Effort was equal: Vue and Angular each needed about 730 to 750 hand-written lines for the three screens.

## Costs accepted

1. Two languages, and no shared code between server and browser.
2. The measurement engine exists twice: C# as the authority, TypeScript in the web app. Both must pass the same shared golden fixtures.
3. More third-party packages with separate release cycles than Angular (619 installed against 396 in the spike).
4. Nuxt UI rough edges found in the spike: it fetches icons from an outside service at runtime unless configured not to, and its inputs do not forward test hooks.

## Not chosen

1. Blazor WebAssembly: first-visit download size, and the weakest UI library ecosystem for our look.
2. Angular: a defensible alternative, stronger on single-vendor stability and structure. Weaker on offline tooling and on escaping the Material look.

## Not verified

1. Nothing was run on a real iPhone or in iOS Safari.
2. The shared measurement script was stopped before finishing. Blazor was not independently measured, and Angular's load-time measurement failed with a timeout that was not investigated.
