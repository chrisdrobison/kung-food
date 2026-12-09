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

Every route needs a signed-in session unless it is marked `meta.public` (`src/router.ts`). `src/features/session/` holds the session store, the guard and the WebAuthn conversion; a signed-out visitor goes to `/sign-in?redirect=...` and back. An unreachable API never leaves a spinner: the check gives up after 5 seconds, and offline behaviour is described in the [architecture plan](../../doc/plans/01-architecture.md) under Frontend. Google sign-in (issue 43): `ContinueWithGoogle.vue` shows **Continue with Google** on sign-in and register only when `GET /api/auth/providers` says so (`useProvidersStore`; unknown or failed means no button and no error). `googleSignIn.ts` builds the navigation URLs (the return path is the guard's, and only a local path) and holds the five refusal slugs the app will show; an unknown `?problem=` shows nothing. `/account` (`AccountPage.vue`, reached from the You tab on phones and the account row at the foot of the sidebar on desktop) lists the sign-in methods (`useSignInMethodsStore`), links Google, and holds the Appearance (System, Light, Dark) and Sign out sections. The shell has no other account controls: `layout/AccountLink.vue` renders the You tab (below `64rem`) or the sidebar row (at and above it), both with `ui/AppAvatar.vue` (initials from `ui/initials.ts`, a person icon with no name) and current on `/account` and its children. The Vite proxy keeps the `Host` header so Google's redirect URI and the app share one origin in development.

The Google button is text only. Google's branding guidance asks for its logo, and none is bundled because no copy has been sourced under a licence we can state; add the official asset here when one is.

## Recipes

`src/features/recipe/` reads the household's recipes from the API. `/recipes` (`RecipesPage.vue`) lists titles in the order the API returns them, with loading, error (the problem's `detail`, with Try again) and empty states; **Add a recipe** (in the empty state and above the list) goes to `/recipes/new`, the editor below. `/recipes/:recipeId` (`RecipePage.vue`) shows `RecipeView.vue`: ingredient groups and step groups in order, a scale (½×, 1×, 2×, 3×) and units (US, metric) that re-render every amount through `src/kitchen/`. The choice is stored per recipe on the device (`kf-recipe-view:<id>`). `recipeFromApi.ts` maps the API's fractions and unit code to a Kitchen quantity with `BigInt` ratios, never floats: a quantity with a `quantityTo` is a range, no unit is a count, and a line with no quantity shows its food and note. A line with no food, or with a quantity the port cannot read (an unknown unit code, a zero denominator), shows its original text with no amount, so the person is never shown a guess. `useWakeLock` keeps the screen on while the recipe is open and does nothing where the browser has no wake lock. Tests take expected amounts from the golden fixtures in `src/fixtures/kitchen/` (`src/test/kitchenFixtures.ts`).

### Importing a recipe

`/recipes/import` (`ImportStartPage.vue`, reached by **Import from a web address** on the recipe list) posts the address and goes to `/recipes/import/:importId` (`ImportPage.vue`), so a reload or a shared link reopens the import. `features/import/ImportScreen.vue` shows one state at a time; `useImport.ts` reads the import and, while it is queued or fetched, again every 1.5 seconds for at most a minute (it stops when the page is left, when the state settles or when it gives up with a readable message and a **Check again** button). An import is never kept offline: when the server cannot be reached the screen says importing needs a connection. A drafted import opens `RecipeEditor` with `imported` (the draft mapped once by `features/recipe/editor/draftFromImport.ts`: parts straight across, no arithmetic; the yield, times, notes, image and author have no field in the editor and are shown only in the page panel) and the `aside` slot holding `ImportSourcePanel.vue`: the page's title as a link that opens in a new tab with `rel="noopener noreferrer"`, never a frame. A line has `imported: { original, unsure, doubtful }`; a doubtful line (read, but possibly wrongly) is flagged "Check this line: the app may have read it wrongly." with an icon and its original text until its quantity, unit or food is edited; an unsure line is flagged with words and an icon, shows its original text and has its quantity, unit and food boxes open, the other lines keep the original under "As written on the page". `toNewRecipe()` then sends the reviewed content with the `importId`. Focus moves to the heading when the state changes. The recipe view shows "Imported from" the page's host as a link when the recipe has provenance.

When the import has `duplicates`, `ImportScreen.vue` passes `DuplicateNotice.vue` (logic in `duplicateNotice.ts`) to the editor's `notice` slot, above the AI notice: a caution alert saying the recipe is from the same page or looks like one the household has, each existing recipe as a link with its reason in words, and the three choices (open one, save anyway with the normal **Save recipe**, or cancel). Nothing is sent for the duplicate; a listed recipe that has since gone opens the normal not found page. The notice is also in the screen's live announcement.

An imported recipe's view also has **Undo import** (`features/recipe/undo/UndoImport.vue`, logic in `useUndoImport.ts`), disabled with its reason while the recipe shows from the copy kept on the device. It opens `ui/AppDialog.vue` with Cancel first and focused, Escape cancelling and focus returning to the action. The wording follows what the client knows (`recipe.imported.edits`, the saves after the first): plain for an unedited recipe, which is sent without the confirmation; the count of lost edits and a button that says so otherwise. If the server answers `import-has-edits` (its `edits` member) to a request sent without it, the dialog switches to the edited wording and asks again. On success the recipe leaves the offline copies (`forgetRecipe`), the app goes to the list and the list shows a one-time notice (`listNotice.ts`). An undone import's own page says what was undone and when and offers **Import again**.

### Recipe history

`/recipes/:recipeId/history` (`RecipeHistoryPage.vue`, reached by **History** on the recipe) shows `features/recipe/history/RecipeHistory.vue`: the versions newest first, who saved each and when (in the browser's locale), and under each the changes since the version before it as sentences. `changeSentences.ts` turns the API's typed changes into text ("Flour: 2 cups → 2½ cups", "Added 1 tsp salt to For the sauce") with the Kitchen display code in the recipe's chosen unit system; a text change that goes with an amount, food or note change of the same line is left out. **Restore this version** is on every version but the current one and asks first; it posts the version the page last saw, and a 409 reloads the list and says someone saved first. History is online only: it is read from the server each time and kept nowhere offline, though a restore refreshes the offline copy of the recipe.

### Recipe editor

`/recipes/new` (`RecipeNewPage.vue`) and `/recipes/:recipeId/edit` (`RecipeEditPage.vue`, reached by **Edit** on the recipe) show `features/recipe/editor/RecipeEditor.vue`. All logic is in `recipeEditor.ts`, a draft model that tests drive without the DOM: `createRecipeEditor(detail?)` holds the title, ingredient groups with lines, and step groups with steps, and builds the `NewRecipe` or `UpdatedRecipe` body.

- A line is typed as text and read by `parseIngredientLine` on every change into four chips: quantity, unit, food, note. Quantity is typed text read again by the Kitchen (`quantityText.ts`), so it stays an exact fraction or a range (`1 1/2`, `1/2 to 1`), never a float; unit is a choice from the Kitchen's units (`unitOptions.ts`) or none. Changing a chip marks the line corrected and the correction is kept while the text is left alone. Editing the text reads it again and replaces the corrections, and the line says so. A line that is already saved starts from its stored parts, not a fresh reading. The text typed is always saved as the line's `text`; a line the parser cannot read is saved with its text and no parts.
- Blank lines, blank steps and new empty groups are dropped on save, so field paths in an API problem match the form. Enter in the last line adds the next; there is no pasting a block, `@` links or history yet (issues 116 to 118).
- Reordering (issue 115): every line, step and group has a handle (a button, 44 by 44 px). Dragging it by mouse or touch uses SortableJS through `ui/AppSortable.vue`, which puts the DOM back as Vue rendered it on drop and reports the move; `moves.ts` and the model apply it. Alt+ArrowUp or Alt+ArrowDown on the handle, or in any field of the row, moves it one place, into the neighbouring group at a group's end; focus stays on the moved item. `useEditorMoves.ts` announces each move in one `aria-live="polite"` region. **Remove group** moves the group's lines (or steps) to the previous group, or the next when it is first; it is not offered while there is only one group. The blank row kept last in each group never moves. `sortablejs` is imported only in `ui/` (lint rule).
- `useRecipeSave.ts` saves: `createRecipe`, or `updateRecipe` with `version` and the ids of what was kept (new things send `id: null`). A missing title, or a quantity the Kitchen cannot read, is shown at its field before anything is sent. A 400 `recipe-invalid` problem carries a `field` (`ApiProblem.field`); its message is shown at that field, which takes focus, and in an alert. A 409 `recipe-changed` says someone else saved first, keeps what was typed and offers **Load the latest version**, which replaces it. An unreachable server says the recipe was not saved and keeps the form. Editing needs a connection: nothing is queued, and the edit page does not open from the saved offline copy.
- After a save `recipeSource.ts` writes the saved recipe and the updated list into the offline store, and the app goes to the recipe. Leaving with unsaved changes asks first (router guard and `beforeunload`).
- The form uses `AppField` (with `compact` for chips), `AppSelect` (a native select) and `AppTextarea`, shown on the UI gallery page at `/ui` in development.

The household is the first one `GET /api/households` returns (`features/household/useHouseholdStore.ts`); there is no household switcher yet.

## Offline data

The service worker still caches no `/api/` response ([ADR 0011](../../doc/decisions/0011-pwa-shell.md)). Instead `features/offline/offlineStore.ts` keeps what the person has read in IndexedDB (`kung-food-offline`): the household id, the recipe list, and each recipe opened. `recipeSource.ts` asks the API first and saves the answer; if the request fails to reach the server or the server answers 5xx, it shows the saved copy with a notice. A 4xx answer (not found, forbidden) is shown as it is, never replaced by a saved copy. The store holds one account's data at a time: `bindOfflineAccount` runs when a session starts and removes everything if the account is not the one that saved it, and `clearOffline` runs on sign-out and when the API answers 401. A request that began before a clear cannot write after it (`offlineEpoch`). Without IndexedDB the app works online only.

## Where things go

`src/ui/` wrappers (`AppButton.vue`), `src/features/<feature>/` (`session/useSessionStore.ts`), `src/pages/`, `src/layout/`, `src/api/`, `src/kitchen/`. A test sits beside the file it tests as `*.test.ts`.

## Run and test

```
npm ci
npm run test
```

Vitest covers the stores (`useSessionStore`), the offline store (against `fake-indexeddb`), the Kitchen port, pages, layout and `ui/` components in jsdom. `npm run test` also writes `test-results/vitest.junit.xml`, which CI summarises and uploads. Browser journeys live in [`tests/KungFood.Acceptance`](../../tests/KungFood.Acceptance/README.md), not here.

The other checks are in [CLAUDE.md](../../CLAUDE.md#commands). Start the app with the AppHost, not `npm run dev` by hand.
