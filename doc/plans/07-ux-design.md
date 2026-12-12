# UX and visual design

Status: direction chosen 2026-12-06; remaining screens not yet designed.

Mock-ups: https://claude.ai/artifact/Te3FPQ1fXSwoW2atW5vnfP (a design canvas, private to the owner's account). Each direction shows the same recipe page on desktop plus a different phone screen.

## Layout principles, whichever direction wins

1. **Desktop shows three things at once**: ingredients, method, and context (photo, verdicts, pantry fit, this week). Nothing is hidden behind tabs that fits on screen.
2. **Phone uses tabs within a recipe** (Ingredients, Method, Notes) and a bottom bar for the four places you go while standing in a kitchen: Recipes, Plan, Pantry, List.
3. **Ingredient groups are visible structure**, with a heading per group and steps labelled by the group they belong to.
4. **Scale and unit controls sit on the ingredient panel**, not in a menu: half, one, double, a custom factor, and "scale by ingredient".
5. **Pantry status is on every ingredient line**: have, substitute available, buy. Status is a labelled chip, never colour alone.
6. **Cook mode is its own full-screen layout**: one step in large type, the ingredients for that step, timers, screen stays on. Built: everything in the first slice ([ADR 0039](../decisions/0039-cook-mode.md)) and timers found in step text ([ADR 0040](../decisions/0040-cook-mode-timers.md)).
7. Touch targets are at least 44 px. Text contrast meets WCAG AA. Light and dark themes come from the same tokens.

## The three directions

| | A · Mise | B · Market | C · Night Kitchen |
|---|---|---|---|
| Character | A precise tool. Calm, dense, fast. | A cookbook you enjoy opening. Editorial. | A kitchen instrument. Dark, high contrast, glanceable. |
| Layout | Left sidebar, then three columns: ingredients, method, context rail. | Top navigation, large title and photo band, two columns below. | Top navigation, split screen: recipe and ingredients left, method right with the active step enlarged. |
| Ground | Warm white `#FAFAF9` | Pale sage `#F5F6F1` | Charcoal `#121416` |
| Ink | `#18181B` | `#16211C` | `#F2F3F4` |
| Primary | Chili red `#C8321A` | Forest green `#173F30` | Amber `#FFB020` |
| Secondary | None | Saffron `#F2B632` | Teal `#5EEAD4` |
| Type | Space Grotesk headings, Inter body | Fraunces headings, Inter body | Manrope throughout |
| Best at | Information density on desktop | Photos and browsing | Cooking with messy hands, evenings |
| Weakest at | Can feel plain without photos | Lower density; more scrolling | Long reading and editing sessions |

## Decision (2026-12-06)

Mise's layout and type with Market's colours, and Night Kitchen for cook mode and the dark theme.

| Token | Light (Mise layout, Market colours) | Dark (Night Kitchen) |
|---|---|---|
| Ground | Pale sage `#F5F6F1` | Charcoal `#121416` |
| Surface | White `#FFFFFF` | `#1C1F23` |
| Sunken surface | `#E7ECE7` | `#24282D` |
| Line | `#D5DDD6` | `#2E3338` |
| Ink | `#16211C` | `#F2F3F4` |
| Muted ink | `#3B4A43` | `#A8B0B8` |
| Primary | Forest green `#173F30` | Amber `#FFB020` |
| Highlight | Saffron `#F2B632` | Teal `#5EEAD4` |
| Headings | Space Grotesk | Manrope |
| Body | Inter | Manrope |

The owner chose Market's palette because it is easier on the eyes than Mise's white and red. The canvas artboards for direction A now show this combination; B's own boards are kept for reference.

### App shell as built

- Window 64 rem (1024 px) and wider: left sidebar of 15 rem with the four destinations as icon and label rows, and the content to its right. Narrower: a bottom bar with the four destinations as icon over label, padded for the device's safe areas. Both show the same items in the same order: Recipes, Plan, Pantry, List, then the account entry (see below).
- The current destination has `aria-current="page"`, a sunken background, bold text and a saffron bar, so it never relies on colour alone. A recipe page keeps Recipes current.
- Recipe panels follow their container, not the window: three columns (Ingredients, Method, Context) from 900 px of content width, tabs (Ingredients, Method, Notes) below. At 1360 px the sidebar leaves about 1120 px, so three columns; at 390 px, tabs with the bottom bar showing.
- A "Skip to content" link is the first focus stop and moves focus to `main`.

### Light theme as built

The light tokens live in `src/web/src/theme.css`, the single source. Role names (ground, surface, sunken, line, ink, muted, primary, highlight) are custom properties, so the dark theme gives the same names new values.

- Nuxt UI's solid primary button uses its `primary` colour at shade 500 in light mode (400 in dark mode). We point `--ui-primary` straight at the primary role, which is forest 800, `#173F30`. Highlight is saffron 400, `#F2B632`, wired to `secondary`. Text on saffron is ink, never white (white on saffron is 1.8:1).
- Forest scale, 50 to 950: `#F0F8F4 #DFF0E8 #C5E1D4 #A3CCB9 #7DB09A #5B947C #417560 #2B5947 #173F30 #0B291E #041810`.
- Saffron scale: `#FFF9F0 #FEF2DC #FFE4B5 #FED486 #F2B632 #E0A61E #BB8800 #926A04 #6F4F00 #533B02 #342301`.
- Neutral (`sage`) scale: ground at 50, sunken at 100, line at 200, muted ink at 600, ink at 900.
- Base radius is 6 px (`--ui-radius: 0.375rem`); Nuxt UI derives its other radii from it. Spacing is Tailwind's default.
- Fonts are self-hosted variable fonts, Latin subset only: Inter and Space Grotesk, both OFL 1.1.

### Touch targets, focus and error colour as built

- The 44 px minimum applies at every width, not only on phones. Every interactive wrapper (button, input, segmented option, tab, sheet close button) is at least 44 by 44 CSS px. Non-interactive chips are exempt. If the dense desktop layout needs smaller controls later, add a wider-screen override then and record it here.
- One focus ring for everything: a 3 px solid outline in the `--kf-focus` token (ink in the light theme) with a 2 px offset, shown on `:focus-visible` only. It lives unlayered in `theme.css` so it beats Nuxt UI's faint per-component outlines. Segmented options hide the real radio, so the ring is drawn on the whole option instead.
- Error text uses red 700 (`--ui-error`) so it meets AA on the ground colour; Nuxt UI's default red 500 does not.

### Dark theme as built

- Same role names, second set of values under `.dark` in `theme.css`, using the palette in the decision table: ground `#121416`, surface `#1C1F23`, sunken `#24282D`, line `#2E3338`, ink `#F2F3F4`, muted `#A8B0B8`, primary amber `#FFB020`, highlight teal `#5EEAD4`. Error text is red 400. Components have no per-theme branch.
- Type: the dark theme keeps Space Grotesk and Inter, not Manrope, so the two themes feel like one product and no third font ships ([ADR 0012](../decisions/0012-dark-theme-keeps-the-light-type.md)). Cook mode may revisit this.
- New roles both themes define: `line-strong` (input, outline button and option boundaries, 3:1 or better; light sage 500, dark `#6B7580`), and `tone-good`, `tone-caution`, `tone-bad` with `-ink` and `-line` variants for chips. Chips use these, never raw palette shades. The light theme's old input border (sage 300, 1.8:1) failed 3:1 and now uses `line-strong`.
- The theme follows the system (`prefers-color-scheme`) until the user picks System, Light or Dark in the Appearance section of the account page. A pick is stored in `localStorage` key `kf-theme`; System removes it. An inline script in `index.html` sets the `dark` class on `<html>` before first paint, so there is no flash. Logic is in `src/ui/theme.ts`, the control is `AppThemeToggle`.
- Contrast: `npm run check:contrast` (after a build, in CI web checks) reads the built CSS, resolves both themes, and fails below 4.5:1 for text and 3:1 for component boundaries on every pairing the wrappers use (listed in `scripts/contrast-pairs.mjs`). It first proves it flags a known-bad pair. Exempt: disabled controls, the saffron or teal highlight bar (decorative; the current item is also bold, sunken and `aria-current`), and chip rings (the label carries the meaning). A new foreground/background pairing in a wrapper must be added to that list.
- Lowest ratios when written: light, text 5.37:1 (error on sunken), component 4.56:1 (`line-strong` on sunken); dark, text 5.13:1 (error on sunken), component 3.16:1 (`line-strong` on sunken).
- Screenshots: `doc/screenshots/58-dark-theme/`.

### Sign-in screens as built

- Register and sign in are single-column forms, at most 24 rem wide and vertically centred, with no navigation: the shell hides the sidebar and bottom bar on routes marked public. The signed-in shell has one account entry: a row with the member's avatar and name at the foot of the sidebar (desktop), or a fifth You tab with the avatar after List (phone). Both open the account page, which holds Appearance and Sign out.
- Fields are labelled, an error is tied to its field (`aria-invalid`, described by the message) and focus moves to the first invalid field. A problem that belongs to no field shows as an alert (`AppAlert`) and takes focus. Notices that are not errors, such as "You are offline", use the caution tone and `role="status"`.
- `AppAlert` uses the chip tones, so its text pairs are the chip pairs already checked by `check:contrast`; it adds no new pairing. An alert always has an icon and words, never colour alone.
- Screenshots: `doc/screenshots/66-sign-in-screens/`.

### Cook mode as built

- Route `/recipes/:recipeId/cook`, opened by a **Cook** button on the recipe (shown only with steps). No side bar or tab bar; the layout is a fixed full-screen column: a header (Close, title, Ingredients), a thin progress bar, the step area and two large Back and Next buttons (56 px) at the bottom, with the safe-area insets respected.
- It always wears the dark tokens (Night Kitchen) through the `kf-night` scope in `theme.css`, whatever the app's theme; the dark theme's values are shared, not copied, so `check:contrast` covers it. Step text is fluid, 1.5rem at 360 px to 2.25rem on a tablet.
- One step at a time, numbered across groups ("Step 3 of 8"), the group name above it, then that step's linked ingredients at the scale and units chosen on the recipe page, and the amount in brackets after each linked mention. Moving: buttons, arrow and Page keys, a deliberate horizontal swipe (60 px and twice as far across as down). The whole list, with check-offs, is one tap away.
- The screen is kept on with a wake lock; where it is missing or refused, one quiet line says so. The step and ticks are kept for the session and in `?step=`. Not built: a scale control in cook mode, voice.

- Timers ([ADR 0040](../decisions/0040-cook-mode-timers.md)): times in a step's text ("30 minutes", "1 hour 15 minutes", "8 to 10 minutes" from its lower end, "45 seconds") are found by code and shown in place as 44 px buttons that start a timer; temperatures, quantities and step numbers are not times. A tray above Back and Next, on every step, lists the running, paused and done timers (done first, then least time left) with time left on the wall clock, Pause or Resume, "+1 min" and Cancel or Dismiss. A finished timer says "Done" until dismissed, announces itself assertively, beeps (Web Audio, up to 10 seconds, with a Sound on/off switch) and vibrates where the phone allows. Timers last the session and survive leaving cook mode; the recipe page says when one is still running. They cannot alert when the app is closed or cook mode is not open.

Market's large title band remains a candidate for cookbook covers and public share pages.

## Words on screen

An explanation is one short sentence: aim for 12 words, never more than 18. A clear heading, label or button needs none. A fact is said once per screen, not again in a note, a warning or a dialog. Anything longer goes behind the info button, `ui/AppInfo.vue` (an icon button with an accessible name that opens a popover). Hints are a few words. An empty state is one sentence and the action. A confirmation is the question, one sentence of consequence and the buttons. Errors still say what is wrong and what to do. Safety, privacy and honesty facts get shorter, never weaker.

## Screens still to design

1. Recipe editor with grouped ingredients.
2. Import review (source beside draft).
3. Week plan on desktop.
4. Pantry and photo capture confirmation.
5. Shopping list in store mode.
6. Library and search results.

## Built: recipe tags

Issue 179, [ADR 0038](../decisions/0038-recipe-tags.md). The editor has a "Tags" field after the notes: a text input where Enter or a comma adds a tag, chips with a remove button each ("Remove tag weeknight"), and a list of the household's tags that start with or contain what is typed (arrow keys, Enter, Escape; at most 8; the ones already added are left out). Adding a tag that is there does nothing and says so. The recipe view shows the tags as links under the facts row. The recipe list has a "Filter by tag" group under the search box: the household's tags and their counts as toggle buttons, most used first, the first 12 and then "Show all tags". Chosen tags are in the address (`?tag=a&tag=b`) beside `q`. The status line says what is shown ("2 recipes match "lentl" tagged weeknight and vegetarian."), "Clear search and filters" appears when nothing matches, and each row shows its tags as small text. Targets are 44 px and nothing scrolls sideways at 360 px.

## Built: the recipe photo

The recipe view has a photo area above the title (issue 169, [ADR 0033](../decisions/0033-recipe-photos.md)): a ready photo as a banner (4:3 on a phone, 16:9 from the `md` breakpoint, at most 24rem tall, cropped to fill) with its blurhash painted behind it, so the title is on the first screen; adding, replacing and removing the photo are in the editor, not the reading view, which shows no photo area when there is no photo. In the editor a chosen photo is held with a preview marked "New photo, saved when you save the recipe" (with **Discard new photo**), and **Remove photo** marks it for removal ("The photo will be removed when you save the recipe", with **Keep the photo**); both count as unsaved changes and are sent only by Save, after the recipe ([ADR 0036](../decisions/0036-photo-saved-with-the-recipe.md), issue 175). A new recipe can be given a photo the same way. While it is made it says "Preparing the photo"; in the editor, when it cannot be made it says why and offers another, and with none there is a quiet **Add a photo**. The recipe list shows a 4rem square thumbnail or a neutral tile. The title block, the three desktop columns and the phone tabs are unchanged; the photo band of the second direction is not built.
