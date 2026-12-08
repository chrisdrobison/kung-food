# Web app

The Vue 3 and TypeScript single-page app, built with Vite and Nuxt UI. It calls the API through a generated client and holds the TypeScript port of the Kitchen engine.

## References

It does not import .NET code. It talks to the API through `src/api/`, generated from `openapi.json`. The AppHost starts it with the API, and `KungFood.Web` publishes its build.

## Rules

Each is checked by an `npm run` script that CI runs.

1. Feature code imports our `ui/` wrappers, never Nuxt UI or Iconify ([hard rule 9](../../CLAUDE.md#hard-rules)). `lint:rule-check` proves the lint rules reject a bad import.
2. Feature code imports only `@/api` for the API. `src/api/generated/` is committed and `check:api` fails when it differs from `openapi.json` ([ADR 0009](../../doc/decisions/0009-generated-api-client.md)).
3. `src/kitchen/` passes the golden fixtures in [`src/fixtures/kitchen/`](../fixtures/kitchen/README.md), the same ones the C# engine passes (`fixtures.test.ts`, and `ingredientLine.test.ts` for the line parser rows in `parse/`).
4. The design tokens reach the built CSS and the fonts are bundled (`check:tokens`). Icons are bundled and the built JS never calls the Iconify service (`check:icons`).

## Sign-in

Every route needs a signed-in session unless it is marked `meta.public` (`src/router.ts`). `src/features/session/` holds the session store, the guard and the WebAuthn conversion; a signed-out visitor goes to `/sign-in?redirect=...` and back. An unreachable API never leaves a spinner: the check gives up after 5 seconds, and offline behaviour is described in the [architecture plan](../../doc/plans/01-architecture.md) under Frontend. Google sign-in (issue 43): `ContinueWithGoogle.vue` shows **Continue with Google** on sign-in and register only when `GET /api/auth/providers` says so (`useProvidersStore`; unknown or failed means no button and no error). `googleSignIn.ts` builds the navigation URLs (the return path is the guard's, and only a local path) and holds the five refusal slugs the app will show; an unknown `?problem=` shows nothing. `/account` (`AccountPage.vue`, from the account menu) lists the sign-in methods (`useSignInMethodsStore`) and links Google. The Vite proxy keeps the `Host` header so Google's redirect URI and the app share one origin in development.

The Google button is text only. Google's branding guidance asks for its logo, and none is bundled because no copy has been sourced under a licence we can state; add the official asset here when one is.

## Sample recipe

`src/features/recipe/` holds one hard-coded recipe (`sampleRecipe.ts`), reachable from the recipes list at `/recipes/sample-lentil-soup`. Scale (½×, 1×, 2×, 3×) and units (US, metric) re-render every amount through `src/kitchen/`, and the choice is stored per recipe on the device (`kf-recipe-view:<id>`). The data lives in the bundle, so the service worker precaches it (`check:pwa` fails if it does not). `useWakeLock` keeps the screen on while the recipe is open and does nothing where the browser has no wake lock. Its tests take the expected text from the golden fixtures in `src/fixtures/kitchen/` (`src/test/kitchenFixtures.ts`).

## Where things go

`src/ui/` wrappers (`AppButton.vue`), `src/features/<feature>/` (`session/useSessionStore.ts`), `src/pages/`, `src/layout/`, `src/api/`, `src/kitchen/`. A test sits beside the file it tests as `*.test.ts`.

## Run and test

```
npm ci
npm run test
```

Vitest covers the stores (`useSessionStore`, `usePingStore`), the Kitchen port, pages, layout and `ui/` components in jsdom. `npm run test` also writes `test-results/vitest.junit.xml`, which CI summarises and uploads. Browser journeys live in [`tests/KungFood.Acceptance`](../../tests/KungFood.Acceptance/README.md), not here.

The other checks are in [CLAUDE.md](../../CLAUDE.md#commands). Start the app with the AppHost, not `npm run dev` by hand.
