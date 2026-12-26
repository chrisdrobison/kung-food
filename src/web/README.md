# Web app

The Vue 3 and TypeScript single-page app, built with Vite and Nuxt UI. It calls the API through a generated client and holds the TypeScript port of the Kitchen engine. What it does is in [the roadmap](../../doc/plans/08-roadmap.md); why it is built this way is in the ADRs ([index](../../doc/decisions/README.md)), and the frontend's design is in [the architecture plan](../../doc/plans/01-architecture.md) under Frontend.

## References

It does not import .NET code. It talks to the API through `src/api/`, generated from `openapi.json`. The AppHost starts it with the API, and `KungFood.Web` publishes its build. Start the app with the AppHost (`./build.ps1 Run`), never with `npm run dev` by hand.

## Where things go

- `src/ui/`: our wrappers over Nuxt UI (`AppButton.vue`, `AppDialog.vue`, `AppField.vue`, `AppSidePanel.vue`, `AppSortable.vue`). Small shared helpers for them sit beside them.
- `src/features/<feature>/`: one folder per feature, with its components, its composables (`useX.ts`), its API calls (`xSource.ts`) and its pure logic as plain `.ts` files that tests drive without the DOM.
- `src/pages/`: one component per route, thin: it composes feature components.
- `src/layout/`: the shell, the side bar and the tab bar (`navItems.ts`).
- The pages before the app is open (sign in, register and their like) use `features/session/EntryPage.vue`; its `kf-entry` scope in `theme.css` makes the controls larger, sizes only.
- `src/api/`: the generated client (`generated/`, committed).
- `src/kitchen/`: the TypeScript port of the Kitchen engine.
- `index.html`: also holds the splash. `src/mountWhenReady.ts` keeps it up until the session guard has settled on a first page, so no page is drawn before we know who is asking.
- `src/router.ts`: routes. A route needs a signed-in session unless it has `meta.public`; `meta.fullscreen` drops the shell, as cook mode does.

A test sits beside the file it tests as `*.test.ts`.

## Rules

Each is checked by a script that `Web-Checks` runs.

1. Feature code imports our `ui/` wrappers, never Nuxt UI, Iconify or `sortablejs` ([hard rule 9](../../CLAUDE.md#hard-rules)). `lint:rule-check` proves the lint rules reject a bad import. A control that has no wrapper gets one in `ui/`, and the wrapper is shown on the gallery page at `/ui` in development.
2. Feature code imports only `@/api` for the API. `src/api/generated/` is committed and `check:api` fails when it differs from `openapi.json` ([ADR 0009](../../doc/decisions/0009-generated-api-client.md)).
3. `src/kitchen/` passes the golden fixtures in [`src/fixtures/kitchen/`](../fixtures/kitchen/README.md), the same ones the C# engine passes (`fixtures.test.ts`, and `ingredientLine.test.ts` for the line parser rows in `parse/`). The browser does no quantity maths of its own: an amount is shown by the Kitchen display code from the API's exact parts (fractions as `BigInt` ratios, never floats), and a sum is made on the server (hard rules 4 and 8).
4. The design tokens reach the built CSS and the fonts are bundled (`check:tokens`). Icons are bundled and the built JS never calls the Iconify service (`check:icons`). Text and its background meet the contrast rules (`check:contrast`).
5. The service worker caches the app shell and no runtime request: no `/api/` response and no photo (`check:pwa`; [ADR 0011](../../doc/decisions/0011-pwa-shell.md)).

## State and offline

Server state is read through a `<thing>Source.ts` that calls the generated client and a `use<Thing>` composable that holds it for the page; Pinia stores are for what several pages share (`useSessionStore`, `useHouseholdStore`). The household is the one chosen on this device, kept in the offline store; with none chosen, or one the account has left, the store picks from `GET /api/households` ([ADR 0068](../../doc/decisions/0068-choosing-a-household.md)). Whatever a feature keeps in memory for a household is dropped when `onHouseholdChanged` fires, and whatever it keeps on the device is keyed by the household's id.

Offline data is not cached by the service worker. `features/offline/offlineStore.ts` keeps what the person has read in IndexedDB (`kung-food-offline`), and a source asks the API first, saves the answer and falls back to the saved copy only when the server cannot be reached or answers 5xx. A 4xx answer is shown as it is, never replaced by a saved copy. The store holds one account's data at a time: it is cleared when another account signs in, on sign-out and on a 401 other than a refused password or passkey (`sign-in-failed`), and a request that began before a clear cannot write after it. Without IndexedDB the app works online only. Every week plan the server answers with is kept under its Monday, and Tonight and the week plan read the kept copy with no connection. The shopping list has its own queue of changes ([ADR 0050](../../doc/decisions/0050-offline-shopping-list.md)).

Each feature says in its ADR whether it works offline. A feature that needs a connection is disabled with its reason in words when offline, never left to fail; nothing is queued unless an ADR says so. A saved recipe or list that is changed by someone else answers 409, and the form keeps what was typed and offers to load the latest.

Something that polls (an import, a photo being made) stops when the page is hidden, when the page is left, when it settles and when the server cannot be reached.

## Adding a feature

1. Add the endpoint to the API and run `./build.ps1 Test-Web --update-golden` once, then `./build.ps1 Generate-Api` so `src/api/generated/` follows `openapi.json`.
2. Make `src/features/<feature>/` with a source, a composable, the pure logic and the components, and a page in `src/pages/` with its route. Add a navigation entry in `layout/navItems.ts` if people should reach it from the shell.
3. Write the Vitest specs first, beside the code ([hard rule 2](../../CLAUDE.md#hard-rules)); take expected amounts from the golden fixtures, not from the code under test.
4. Use the `ui/` wrappers. If a control is missing, add a wrapper.
5. Record why in an ADR and update the roadmap in the same change (hard rule 6).

## Conventions

- Accessibility: every control has a name, a state change is announced through a `role="status"` or `aria-live="polite"` region, focus moves to the heading when a screen changes, a dialog (`ui/AppDialog.vue`) puts Cancel first and focused, closes on Escape and returns focus to what opened it (an `AppMenu` item runs after the menu has closed and focus is back on its button, so a dialog it opens returns focus to that button), and a touch target has a tap area of at least 44 by 44 px, drawn smaller where the pointer is a finger (a mouse gets 24 px or more, see [ADR 0084](../../doc/decisions/0084-control-sizes-follow-the-pointer.md); words inside a sentence, `ui/AppTextPopover.vue`, are the exception, [ADR 0196](../../doc/decisions/0196-ingredients-named-in-a-step-are-found-when-shown.md)).
- What an action led to is a toast ([ADR 0163](../../doc/decisions/0163-toasts-for-what-an-action-led-to.md)): `useAppToast().say(...)` when it worked, `useErrorToast(problem)` when it did not, and `useAppToast().offerUndo(words, undo)` when it can be taken back: one Undo at a time, where `undo` answers with a sentence when it failed ([ADR 0171](../../doc/decisions/0171-side-panel-undo-on-a-toast-and-drawn-covers.md)). A toast fades by itself and is read out, so do not announce it a second time. `AppAlert` is for what must stay: something that could not be loaded, a warning, an instruction, a report to read. A field's own error stays at the field, and a status line beside a control in an open dialog is fine.
- A side panel (`ui/AppSidePanel.vue`) is for looking something up or a short form. It lies over the page, or with `beside` stands next to it from 80rem while the page stays in use; never a panel on a panel. It is a bottom sheet under 64rem. It publishes `--kf-panel-width` and, beside, `--kf-panel-room` on the root element.
- A list with no small limit draws its rows with `ui/AppLongRows.vue` inside its `ul`, never a plain `v-for`: only the rows near the view are drawn ([ADR 0194](../../doc/decisions/0194-long-lists-draw-only-the-rows-near-the-view.md)). Give it `keep` for the row a panel is open on, `remember` on a page people come back to, and `attributes` for a hook that must be found on a row that is not drawn.
- A recipe with no photo shows `features/recipe/cover/RecipeCover.vue`, drawn from the words of its title (`chooseCover.ts`). A photo still being prepared keeps its own placeholder.
- Sizes: a wrapper reads `--kf-control`, `--kf-chip`, `--kf-target` and their siblings from `theme.css` (for example `min-h-(--kf-control)`), never a fixed height or `min-h-11`, and puts `kf-hit` on a control that is smaller than a finger. A text link is `inline-flex min-h-(--kf-hit) items-center`, which is 44 px on touch and changes nothing with a mouse. A field's label is part of its tap area only when it touches the field, so a field with a hidden label, or with something between the two, is at least `--kf-hit` high itself. The values change with `pointer: coarse`, and cook mode (`.kf-night`) sets its own.
- Hooks for the acceptance journeys are `data-*` attributes named for the thing (`data-recipe-list`, `data-shopping-item`), set on the element the journey reads or acts on, not `class` or text. Grep `data-` in the feature to find them.
- The recipe view's scale and units are kept per recipe on the device; cook mode reads the same choice. A recipe with none starts in the units last chosen (`getLastUnits` in `useRecipeViewSettings.ts`).
- The side bar (cookbooks) and the recipe list (cookbooks and tags) share one store, `features/recipe/useCookbooksAndTagsStore.ts`, for their counts. A source that changes a recipe, tag or cookbook calls `announceRecipesChanged()` (`recipesChange.ts`), which makes the store read again; a new source that does so must call it. `AppShell` turns the store on only for a signed-in shell. Recipe rows are `features/recipe/RecipeCard.vue`; the side bar entries are `layout/SideBarCookbooks.vue`. See [ADR 0085](../../doc/decisions/0085-side-bar-leads-to-cookbooks-and-tags.md).
- `bg-primary` is the button's green and `text-primary` is the link colour (`--kf-link`), a lighter green in the dark theme. Something in the main colour that alone shows a state on a panel uses the link colour.
- Cook mode's night theme is the `.kf-night` scope in `theme.css`. Anything portalled out of it must target `#kf-night` (`AppSidePanel` and `AppDialog` have a `portal` prop), or it falls back to the app's theme.
- Times are stored as wall-clock end times, never as tick counts, so a timer survives a hidden tab.

## Run and test

```
./build.ps1 Web-Checks      # npm ci, lint, typecheck, build, the check:* scripts and Vitest
./build.ps1 Generate-Api    # regenerate src/api/generated/ after an API change
```

Vitest runs in jsdom: stores, composables, the offline store (against `fake-indexeddb`), the Kitchen port, pages, layout and `ui/` components. It writes `test-results/vitest.junit.xml`, which CI summarises and uploads. A test of a timer uses `vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] })` with `vi.setSystemTime`, and stubs `AudioContext` and `navigator.vibrate`; the display lags the clock by up to a second, so assert time left with a one-second tolerance. Browser journeys live in [`tests/KungFood.Acceptance`](../../tests/KungFood.Acceptance/README.md), not here. The other checks are in [CLAUDE.md](../../CLAUDE.md#commands).
