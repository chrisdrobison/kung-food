# UX and visual design

Status: direction chosen 2026-12-06. A design upgrade is planned in [12](12-design-upgrade.md); this page describes each screen until its slice is built.

Mock-ups: https://claude.ai/artifact/Te3FPQ1fXSwoW2atW5vnfP (a design canvas, private to the owner's account). Each direction shows the same recipe page on desktop plus a different phone screen.

## Layout principles, whichever direction wins

1. **Desktop shows three things at once**: ingredients, method, and context (photo, verdicts, pantry fit, this week). Nothing is hidden behind tabs that fits on screen.
2. **Phone uses tabs within a recipe** (Ingredients, Instructions, Notes) and a bottom bar for the four places you go while standing in a kitchen: Recipes, Plan, Pantry, List.
3. **Ingredient groups are visible structure**, with a heading per group and steps labelled by the group they belong to.
4. **Scale and unit controls sit on the ingredient panel**, in one row: servings and units in view, the factors and "scale by ingredient" in a menu ([ADR 0160](../decisions/0160-one-scale-and-units-row.md)).
5. **Pantry status is on every ingredient line**: have, substitute available, buy. Status is a labelled chip, never colour alone.
6. **Cook mode is its own full-screen layout**: one step in large type, the ingredients for that step, timers, screen stays on.
7. Control sizes follow the pointer: dense with a mouse, and on touch a tap area of at least 44 px ([ADR 0084](../decisions/0084-control-sizes-follow-the-pointer.md)). Text contrast meets WCAG AA. Light and dark themes come from the same tokens.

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

## Decision (2026-12-06, palette and sizes revised 2026-12-15)

Mise's layout and type with a forest-green palette in both themes. Night Kitchen's charcoal and amber are cook mode's alone. [ADR 0084](../decisions/0084-control-sizes-follow-the-pointer.md) records the revision.

| Token | Light | Dark | Cook mode |
|---|---|---|---|
| Ground | `#FBFCFA` | `#101412` | `#121416` |
| Surface | White `#FFFFFF` | `#171C19` | `#1C1F23` |
| Side bar | `#F5F7F3` | `#0C100E` | `#121416` |
| Sunken surface | `#EFF2ED` | `#1F2622` | `#24282D` |
| Line | `#DFE5DF` | `#2A332E` | `#2E3338` |
| Strong line (fields) | `#7D8B82` | `#708077` | `#6B7580` |
| Ink | `#141D18` | `#EEF2EF` | `#F2F3F4` |
| Muted ink | `#56635B` | `#A3AFA8` | `#A8B0B8` |
| Primary | Forest green `#173F30` | Green `#7FCBA5` | Amber `#FFB020` |
| On primary | `#FFFFFF` | `#08201A` | `#1C1F23` |
| Accent soft, its text | `#E3EFE8`, `#173F30` | `#1D3A2C`, `#B8E8D0` | `#3A2C0A`, `#FFD98C` |
| Headings | Space Grotesk | Space Grotesk | Space Grotesk |
| Body | Inter | Inter | Inter |

Saffron means caution only (the chip tones). The side bar, current destination and the soft accent are new roles; the saffron "highlight" role and the bars under titles are gone.

### App shell

- Window 64 rem (1024 px) and wider: left sidebar of 15 rem with the four destinations as icon and label rows, and the content to its right. Narrower: a bottom bar with the four destinations as icon over label, padded for the device's safe areas. Both show the same items in the same order: Recipes, Plan, Pantry, List, then the account entry (see below).
- The current destination has `aria-current="page"`, bold text on the soft accent ground, so it never relies on colour alone. The desktop side bar has its own ground (side bar). A recipe page keeps Recipes current.
- Recipe panels follow their container, not the window: from 900 px of content width two columns that share the width 2 to 3, the ingredients (at least 20 rem, kept in view while the page scrolls) and the instructions with the notes under them; tabs (Ingredients, Instructions and, when there are notes, Notes) below. At 1360 px the sidebar leaves about 1120 px, so two columns; at 390 px, tabs with the bottom bar showing. See [ADR 0086](../decisions/0086-ingredients-first-and-one-line-editor.md).
- A "Skip to content" link is the first focus stop and moves focus to `main`.

### Light theme

The light tokens live in `src/web/src/theme.css`, the single source. Role names (ground, surface, side bar, sunken, line, ink, muted, primary, on primary, accent soft) are custom properties, so the dark theme gives the same names new values.

- Nuxt UI's solid primary button uses its `primary` colour at shade 500 in light mode (400 in dark mode). We point `--ui-primary` straight at the primary role (`#173F30`) and `--ui-text-inverted` at on primary.
- Forest scale, 50 to 950: `#F0F8F4 #DFF0E8 #C5E1D4 #A3CCB9 #7DB09A #5B947C #417560 #2B5947 #173F30 #0B291E #041810`. Saffron and neutral (`sage`) scales stay in the theme for Nuxt UI; the roles above no longer read them, except cook mode's tones.
- Base radius is 6 px (`--ui-radius: 0.375rem`); Nuxt UI derives its other radii from it. Spacing is Tailwind's default.
- Fonts are self-hosted variable fonts, Latin subset only: Inter and Space Grotesk, both OFL 1.1.

### Control sizes, focus and error colour

- Sizes are custom properties in `theme.css` (`--kf-control` and its siblings) that the wrappers read; none asks what the pointer is. With a mouse a button, field, select or tab is 34 px high, a small button, icon button or chip 28 px. Under `pointer: coarse` a button, field or tab is drawn at 40 px and a chip at 32 px, and `kf-hit` gives every control a tap area of at least 44 by 44 px; a field's label is part of its tap area, and the hit areas of neighbours do not overlap (rows of chips get a 12 px gap on touch). Rows and links that are the target themselves are 34 px, or 44 px on touch. Field text is 16 px on touch, because iOS zooms in on a smaller one. Cook mode (`.kf-night`) sets its own sizes, all 44 px, and keeps them with either pointer.
- A button or chip with a text label has a faint outline (`line`); its label identifies it. A field, select or checkbox has the strong line, which keeps 3:1.
- One focus ring for everything: a 3 px solid outline in the `--kf-focus` token (ink) with a 2 px offset, shown on `:focus-visible` only. It lives unlayered in `theme.css` so it beats Nuxt UI's faint per-component outlines. Segmented options hide the real radio, so the ring is drawn on the whole option instead.
- Error text uses red 700 in light and red 400 in dark (`--ui-error`) so it meets AA; Nuxt UI's default red 500 does not.

### Dark theme

- Same role names, second set of values under `.dark` in `theme.css` (the dark column above). The main colour is green, as in the light theme. Error text is red 400. Components have no per-theme branch.
- Type: the dark theme keeps Space Grotesk and Inter, not Manrope, so the two themes feel like one product and no third font ships ([ADR 0012](../decisions/0012-dark-theme-keeps-the-light-type.md)).
- Roles both themes define: `line-strong` (field, select and checkbox boundaries, 3:1 or better), `tone-good`, `tone-caution`, `tone-bad` with `-ink` and `-line` variants for chips (chips use these, never raw palette shades), side bar, and accent soft with its ink.
- The theme follows the system (`prefers-color-scheme`) until the user picks System, Light or Dark in the Appearance section of the account page. A pick is stored in `localStorage` key `kf-theme`; System removes it. An inline script in `index.html` sets the `dark` class on `<html>` before first paint, so there is no flash. Logic is in `src/ui/theme.ts`, the control is `AppThemeToggle`.
- Contrast: `npm run check:contrast` (after a build, in CI web checks) reads the built CSS, resolves the light theme, the dark theme and cook mode (from `.kf-night` alone), and fails below 4.5:1 for text and 3:1 for the boundaries that identify a control, on every pairing the wrappers use (listed in `scripts/contrast-pairs.mjs`). It first proves it flags a known-bad pair. Exempt: disabled controls and the outlines of buttons, chips and options (the label identifies them). A new foreground/background pairing in a wrapper must be added to that list.
- Lowest ratios when written: light, text 4.93:1 (muted on line), component 3.16:1 (`line-strong` on sunken); dark, text 5.34:1 (error on sunken), component 3.71:1 (`line-strong` on sunken); cook mode, text 5.13:1 (error on sunken), component 3.16:1.
- Screenshots: `doc/screenshots/58-dark-theme/` (the earlier look), `doc/screenshots/341-control-sizes-and-colours/`.

### Sign-in screens

- Register and sign in are single-column forms, at most 24 rem wide and vertically centred, with no navigation: the shell hides the sidebar and bottom bar on routes marked public. The signed-in shell has one account entry: a row with the member's avatar and name at the foot of the sidebar (desktop), or a fifth You tab with the avatar after List (phone). Both open the account page, which holds Appearance and Sign out.
- Fields are labelled, an error is tied to its field (`aria-invalid`, described by the message) and focus moves to the first invalid field. A problem that belongs to no field shows as a toast ([ADR 0163](../decisions/0163-toasts-for-what-an-action-led-to.md)). Notices that are not errors, such as "You are offline", use the caution tone and `role="status"`.
- `AppAlert` uses the chip tones, so its text pairs are the chip pairs already checked by `check:contrast`; it adds no new pairing. An alert always has an icon and words, never colour alone.
- Screenshots: `doc/screenshots/66-sign-in-screens/`.

### Cook mode

- Route `/recipes/:recipeId/cook`, opened by a **Cook** button on the recipe (shown only with steps). No side bar or tab bar; the layout is a fixed full-screen column: a header (Close, title, Ingredients), a thin progress bar, the step area and two large Back and Next buttons (56 px) at the bottom, with the safe-area insets respected.
- It always wears its own charcoal and amber tokens (Night Kitchen) and its 44 px control sizes through the `kf-night` scope in `theme.css`, whatever the app's theme; `check:contrast` resolves that scope on its own. Step text is fluid, 1.5rem at 360 px to 2.25rem on a tablet.
- One step at a time, numbered across groups ("Step 3 of 8"), the group name above it, then that step's linked ingredients at the scale and units chosen on the recipe page, and the amount in brackets after each linked mention. Moving: buttons, arrow and Page keys, a deliberate horizontal swipe (60 px and twice as far across as down). The whole list, with check-offs, is one tap away.
- The screen is kept on with a wake lock; where it is missing or refused, one quiet line says so. The step and ticks are kept for the session and in `?step=`.

- Timers: times in a step's text are found by code and shown in place as buttons that start a timer, with a tray of running timers on every step; see [ADR 0040](../decisions/0040-cook-mode-timers.md).

Market's large title band remains a candidate for cookbook covers and public share pages.

## Words on screen

An explanation is one short sentence: aim for 12 words, never more than 18. A clear heading, label or button needs none. A fact is said once per screen, not again in a note, a warning or a dialog. Anything longer goes behind the info button, `ui/AppInfo.vue` (an icon button with an accessible name that opens a popover). Hints are a few words. An empty state is one sentence and the action. A confirmation is the question, one sentence of consequence and the buttons. Errors still say what is wrong and what to do. Safety, privacy and honesty facts get shorter, never weaker.

The text behind an info button opens with what the thing is for and why someone would use it, in words a cook knows. How to use it comes next, limits last. It explains every mark or word on screen that needs it, points only at things the reader can see, and names no internals (ledger, catalogue, eater, verdict). The button's name matches the heading it sits beside. Check a new one by asking someone who sees only that screen what the feature is for.

## Screens still to design

1. Recipe editor with grouped ingredients. Done in epic 340 (issue 343): see "The recipe page and the editor" below.
2. Import review (source beside draft).
3. Week plan on desktop. Done in epic 340 (issue 345): see "The week plan" below.
4. Pantry and photo capture confirmation. The pantry page is done in epic 340 (issue 344): see "The shopping list and the pantry" below.
5. Shopping list in store mode. The list's rows are done in epic 340 (issue 344), below.
6. Library and search results.

## The recipe list and the side bar

From 1024 px the side bar lists the 5 cookbooks and the 5 tags with most recipes, each with its count, under the main links; each leads to the list filtered by that one thing. Below that width the same entries are one scrolling row of toggles. Search, Filter and Add (the one filled button, a menu of four ways to add) sit in one line with the side bar and two lines without; a Filter sheet holds every cookbook and tag. A recipe is a card: a photo grid from 640 px, rows below. See [ADR 0085](../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md); screenshots in `doc/screenshots/342-side-bar-and-recipe-list/`.

## Recipe tags

Tags are added in the editor with suggestions from the household's tags, shown as links on the recipe, and used to filter the recipe list beside search; the address carries the chosen tags. The list's tag filter is in the side bar, the phone's chip row and the Filter sheet ([ADR 0085](../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md)). Targets are 44 px and nothing scrolls sideways at 360 px. See [ADR 0038](../decisions/0038-recipe-tags.md).

## The recipe photo

The recipe view has the photo beside the title, on the right: 4:3 and 15 rem wide from 640 px, an 88 px square below that, cropped to fill, with its blurhash painted behind it, so the first ingredient is on the first screen, and no photo area when there is no photo. Adding, replacing and removing the photo are in the editor, not the reading view, and are sent only by Save. The recipe list shows a 4:3 photo in a grid from 640 px, a 60 px photo in a row below, or a neutral tile. See [ADR 0033](../decisions/0033-recipe-photos.md) and [ADR 0036](../decisions/0036-photo-saved-with-the-recipe.md).

## The recipe page and the editor

The header is the title and the photo side by side, with everything above the ingredients in the column beside the photo (the photo spans two rows from 640 px), the source (only for an assistant or a page), one line of facts that includes when it was last cooked, a warning for each food an eater must avoid, then the buttons: Cook (the one filled button), Plan, Add to shopping, Cooked this and a menu "More for this recipe" (Edit, Cookbooks, History, Download, Delete last). What needs a connection is said once in one line. The ingredients stay in view beside the method; the weight note is under them. Above them is one row: the servings stepper, the units menu and a menu with the factors, "Scale from what you have" and "Scale to your pan"; a scaled recipe says "1½× · Reset" below it. See [ADR 0160](../decisions/0160-one-scale-and-units-row.md). The name of each ingredient group and each group of steps sits on a tinted band.

A cookbook page has Add recipes as its one filled button and a menu for editing, changing the order and deleting; each recipe card has a menu to remove it from the cookbook. History is a ruled list with Restore this version in a menu on each row. The Cooked section lists each cook with one menu (Edit, Delete) and is not drawn for a recipe never cooked.

The editor has a bar at the top with the title, Cancel and Save recipe (the one filled button; "Save" on a phone). An ingredient, a group, a step and a note are each one line with a handle and a menu; the parts of an ingredient open when they have an error or the reader or AI was unsure of the line. See [ADR 0086](../decisions/0086-ingredients-first-and-one-line-editor.md); screenshots in `doc/screenshots/343-recipe-page-cookbooks-editor/`.

## The shopping list and the pantry

The shopping header is one line from 1024 px: the title, "3 of 14 checked", an info button for estimated weights (only when an item has one), the field "Add an item" with the filled Add, and a menu "More for the shopping list" (units, Put checked in pantry, Clear checked). A row is a checkbox, the name, the recipes in small muted type cut to one line, the amount and a menu "More for flour"; the whole row but the menu ticks the item. Aisles are one, two (from 1024 px) or three (from 1536 px) columns.

The pantry header is the title with the number of foods, one field "Add a food" (with "Put in" when there are two or more locations), From a photo and a menu "More for the pantry" (Add a location, Manage locations). A row is the name, the amount, a state button (Have outlined, Low saffron, Out red) and a menu "More for Peas" (Set amount, Move to each other location, Remove from the location). Locations are a grid at least 18 rem wide. Rows are 38 px high with a mouse and at least 44 px on touch. See [ADR 0087](../decisions/0087-shopping-and-pantry-in-one-line-rows.md); screenshots in `doc/screenshots/344-shopping-and-pantry-lists/`.

## The week plan

The heading is the week ("14 to 20 December 2026") with icon buttons for the week before and after, and "This week" when another week is open. Suggest meals is the one filled button, then Add to shopping and a menu "More for the plan" with the calendar feed, which opens in a dialog. Why a button is off is one muted line under the header. From 1280 px the days are seven equal columns in one outlined block, today tinted and marked "Today", Add at the foot of each; narrower they are one under the other with Add at the right of the day's name. A meal has no box: a photo (a plain tile when the recipe has none), the name, then time and scale on one line, and below it only what there is to say (who eats, a note, food warnings). Its menu "More for {name}" has Cook, Plan leftovers, Edit, Move and Remove. "How did it go?" and the verdicts stay on the meal. See [ADR 0088](../decisions/0088-the-week-at-a-glance.md); screenshots in `doc/screenshots/345-week-plan/`.

## The account page and import

The account page has no boxes: each section is a heading (to the left from 1024 px, above below that) and rows divided by lines, and no button on the page is filled. A row is a name, a value and an action: an icon button, a menu "More for {name}" (destructive item last), or a small button. "People who eat here" shows each person with the foods they do not eat in one line; Foods, Rename and Remove are in the row's menu, and the foods open in a dialog. Renaming and adding open a one-line form in the row, one at a time. "Make a token" opens a dialog; the made token stays on the page above the tokens, never in the dialog. Import has its notes behind an info button, the field and its one filled button on a line, the queue as rows with a Discard menu, and the recipes of a document as rows under one bar. Sign-in, register and consent have one filled button each. See [ADR 0089](../decisions/0089-account-and-import-in-rows.md); screenshots in `doc/screenshots/346-account-import-sign-in/`.
