# 0039: Cook mode is a full-screen route that shows one step at a time

Date: 2026-12-09. Status: accepted.

## Context

Issue 182, the first slice of the cook-mode epic (16). The recipe page is for reading. Someone cooking from a phone, with messy hands, needs one step at a time in type that can be read from the counter, on a screen that stays awake, and it must work with the network off for a recipe already opened on the device. The plan ([07](../plans/07-ux-design.md)) calls cook mode "its own full-screen layout" in the Night Kitchen direction. This slice is the web app only: no API, domain, database or OpenAPI change.

## Decision

1. **Route.** `/recipes/:recipeId/cook` (`pages/RecipeCookPage.vue`, `features/recipe/cook/CookMode.vue`). The route has `meta.fullscreen`, and `AppShell` draws no side bar and no bottom tab bar for a route with it, as it does for a public one. A **Cook** button (primary) on the recipe page opens it and is shown only when the recipe has at least one step. The page reads the recipe with `useRecipe`, as the recipe page does: network first, the kept copy when the network fails, so a recipe opened before opens offline. A recipe that is not found or cannot be read shows the recipe page's states with a link back; a recipe with no steps says so.
2. **Appearance.** Cook mode always uses the dark theme's tokens, whatever the app's theme, scoped to its own layout by the class `kf-night` in `theme.css`. `.kf-night` shares the dark theme's value block (`.dark, .kf-night`) so there is one set of dark values, and repeats the derived properties (`--color-*`, `--ui-*`, `--kf-focus`) because a custom property that refers to another is resolved where it is declared and a nested scope would otherwise inherit the light result. No new colour. `check:contrast` reads the shared block, so the dark pairs it checks are the ones cook mode shows. Type: the step text is `clamp(1.5rem, 1.1rem + 1.8vw, 2.25rem)` (24 px at 360 px wide, 36 px from about 1000 px), line height 1.45, at most 40rem wide, never clipped; a long step scrolls inside the step area.
3. **One step at a time.** Steps are numbered across all step groups ("Step 3 of 8"); the group's name, when it has one, shows above the step. A thin `role="progressbar"` (`aria-valuenow`, `aria-valuemax`, `aria-valuetext` "Step 3 of 8") shows the position.
4. **That step's ingredients** are the lines the step links (ADR 0019), once each, in the order of the links, under the step text, with the amount at the scale and units chosen on the recipe page. They come from the same per-recipe choice kept on the device (`useRecipeView`, ADR 0035) and the same `ingredientAmount` the recipe page uses, so there is no new quantity maths (hard rule 8). Cook mode has no scale control. When the scale is not 1× a quiet line says "Scaled 2×", or "9 servings" when the recipe's yield has an amount and a unit. A linked mention inside the step text is marked as on the recipe page and followed by its scaled amount in brackets ("Add the olive oil (4 tbsp)"). A step that links nothing shows no list and no heading.
5. **Moving.** Back and Next sit at the bottom, in two equal halves, at least 56 px tall (`min-h-14`). Back is disabled on the first step; on the last, Next is **Finish**, which clears what was kept and returns to the recipe. Also the left and right arrow keys and Page Up and Page Down (ignored while the ingredient panel is open or with a modifier key), and a horizontal swipe on touch. **Swipe rule:** one finger; the horizontal distance is at least 60 px and at least twice the vertical distance; left is next, right is back. Anything else, scrolling a long step included, does nothing. Each change moves focus to the step heading and announces "Step 4 of 8" in a polite live region. The slide-in animation runs only without `prefers-reduced-motion: reduce`.
6. **All ingredients.** An **Ingredients** button opens the list, grouped as on the recipe with scaled amounts, in `AppSheet`, with a checkbox on each line. `AppSheet` gained an optional `portal` (a selector) so the panel is drawn inside the cook-mode layout and keeps the night tokens; a portal to `body` would leave the dark island. Ticks are kept while cook mode is open and across steps; closing the panel returns focus to its button.
7. **Screen stays on.** `useWakeLock` (already used on the recipe page) takes the lock on opening, again when the page is visible again and releases it on leaving. It now also reports `unavailable` when the browser has no wake lock or refuses the request; cook mode then shows one quiet line, "This browser may let the screen sleep.", and nothing else changes.
8. **Resume.** The step and the ticked ingredient ids are kept per recipe in `sessionStorage` (`kf-cook:<recipeId>`), not `localStorage`, so a new visit on another day starts at step 1. They are saved for the recipe's version (`edits`, the saves after the first) and discarded when it differs. Finish clears them; leaving by Close or Escape keeps them. The step is also in the address as `?step=3`, written with `replace` so one press of Back leaves cook mode. A valid `step` in the address wins over the kept one; a value that is not a step of the recipe opens step 1.
9. **Leaving.** A **Close** link at the top returns to the recipe, and so does Escape when no panel is open. No confirmation. The recipe's offline copy is not touched.
10. **Layout and access.** 360 px wide with no sideways scroll, in portrait and landscape; the header, progress bar and buttons respect the safe-area insets; every control is labelled and at least 44 px (the two main buttons 56 px).
11. **Hooks for tests.** `data-cook-mode`, `data-cook-heading`, `data-cook-text`, `data-cook-group`, `data-cook-step-area`, `data-step-ingredient` (with `data-amount` and `data-name`), `data-step-link`, `data-inline-amount`, `data-scale-note`, `data-wake-note`, `data-offline-note`, `data-cook-announcement`, `data-cook-ingredient` in the panel.

## Not chosen

1. **`localStorage` for the place.** A recipe cooked last week would open at its last step.
2. **A cook-mode scale control.** The scale is chosen on the recipe page, where the servings stepper and the units already are; one place to change it is enough for the first slice. Added later: see the addendum.
3. **A push per step.** It would take many presses of Back to leave.
4. **Re-reading the recipe's own theme tokens through a `dark` class on the wrapper alone.** Derived custom properties would stay light (see 2).

## Left for later

- Timers found in step text: done in [ADR 0040](0040-cook-mode-timers.md) (issue 184).
- A scale control inside cook mode: done (Addendum).
- Voice control, and the cook log (issue 18).
- A cook-mode-only type revisit (ADR 0012 left it open).
- Checking the screen wake lock and offline cook mode on a real iPhone (roadmap, phase 0).

## Addendum, 2026-12-14: a scale control in cook mode (issue 288)

A **Scale: 2×** button (or "Scale: 9 servings" when the recipe's yield has an amount and a unit) sits above Back and Next, full width and 56 px tall, so a thumb reaches it. It opens an `AppSheet` holding `features/recipe/RecipeScale.vue`, the servings stepper, the factor choices and the "Scaled by" words that the recipe page used inline; both pages now use that one component, and a recipe with no yield gets the factors only. It replaces the "Scaled 2×" line (`data-scale-note`), so the scale is stated once. The chosen scale is still the one `kf-recipe-view:<recipeId>` in `localStorage` (`useRecipeView`), so it is kept on resume, on the recipe page and offline with no new store. A change is announced in the polite region ("Scale: 2×"); Escape closes the sheet and the arrow keys do not change step while it is open.

Timers and step text are not rescaled: cooking time does not follow quantity, and a step's text is never rewritten; only the linked amounts, which are computed from the scale, change.

Added later: see [0179](0179-cook-mode-get-ready-one-step-and-how-it-went.md): a Get ready stage, no amounts in the step text, the scale in place, ingredients in a column or side panel, one progress bar per step, and Finish asks how it was instead of leaving.
