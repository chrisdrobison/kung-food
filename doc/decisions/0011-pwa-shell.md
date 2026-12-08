# 0011: PWA shell with a prompted update and no runtime caching

Date: 2026-12-07. Status: accepted.

## Context

[ADR 0003](0003-vue-frontend.md) chose `vite-plugin-pwa` for offline. The app must install to a phone's home screen, open with the network off after one online visit, ask before swapping to a new version, and never call an outside origin. The API authenticates with a session cookie, so any cached response could belong to one person and be shown to another on a shared device.

## Decision

1. `vite-plugin-pwa` in `generateSW` mode with `registerType: 'prompt'`. The manifest is declared in `vite.config.ts`: name, `start_url` and `scope` `/`, `display: standalone`, `theme_color` the primary token (`forest-800`), `background_color` the ground token (`sage-50`), and 192 and 512 pixel PNG icons (the 512 also as maskable) in `public/`, drawn from `public/icon.svg`.
2. The service worker precaches the build output: HTML, scripts, styles, the self-hosted woff2 fonts, the icons and the manifest. Navigations fall back to the precached `index.html`, except paths under `/api/`.
3. There are no runtime caching routes. `/api/...` is never served from the precache or any cache, and nothing per-user is stored. Offline data is kept by the app in IndexedDB, not the Cache Storage: recipes read from the API since issue 113, held for one account at a time and cleared on sign-out; the write queue is a later slice.
4. A new version waits. `src/layout/UpdatePrompt.vue`, built from `AppButton`, shows "A new version is ready." with Later and Update. Update activates the waiting worker and reloads; Later hides the prompt until the next visit.
5. `npm run check:pwa` fails the build when the output has no valid manifest or no worker precaching the shell, and proves its own failure cases against broken copies of `dist/`. CI runs it in the web checks.

## Why

1. Precaching the whole build gives an offline cold start with no per-request logic to get wrong.
2. Prompting, not silently updating, keeps a person from losing a half-edited form to a reload.
3. Leaving the API out of every cache removes the shared-device leak by construction rather than by remembering to vary a cache key.

## Costs accepted

1. Every deploy changes the precache, so a returning visitor downloads the changed files once; unchanged hashed files are reused.
2. The offline load and the update flow are proved by driving Chrome by hand-run script, not in CI, because that needs `playwright-core` and a Chrome binary that the web checks job does not install.
3. iOS Safari behaviour (install from the share sheet, eviction of storage after weeks unused) is not covered by automation. The roadmap keeps the real iPhone check.

## Not chosen

1. `injectManifest` with a hand-written worker: control we do not need yet, and more code to test.
2. `registerType: 'autoUpdate'`: reloads without asking.
3. Stale-while-revalidate for the API: fast offline reads, but caches per-user data under a shared origin.
