# UX and visual design

Status: direction chosen 2026-12-06. A design upgrade is planned in [12](12-design-upgrade.md); this page describes each screen until its slice is built.

Mock-ups: https://claude.ai/artifact/Te3FPQ1fXSwoW2atW5vnfP (a design canvas, private to the owner's account). Each direction shows the same recipe page on desktop plus a different phone screen.

## Layout principles, whichever direction wins

1. **Desktop shows three things at once**: ingredients, method, and context (photo, verdicts, pantry fit, this week). Nothing is hidden behind tabs that fits on screen.
2. **Phone uses tabs within a recipe** (Ingredients, Instructions, Notes) and a bottom bar for the places you go most, Recipes, Tonight, Plan and Shopping, with the rest under More ([ADR 0685](../decisions/0685-more-in-the-phones-bottom-bar.md)).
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

## Decision (2026-12-06, revised 2026-12-15 and 2026-12-23)

The colours, type and bars of [the design upgrade](12-design-upgrade.md), over Mise's layout. [ADR 0169](../decisions/0169-green-bars-new-type-and-two-greens.md) records it; `src/web/src/theme.css` holds the values.

| Token | Light | Dark | Cook mode |
|---|---|---|---|
| Ground | `#FFFFFF` | `#111714` | `#0F261C` |
| Surface | `#FFFFFF` | `#1C2521` | `#163627` |
| Sunken surface | `#F1F4F0` | `#26312C` | `#24503D` |
| Line | `#DFE5DF` | `#2B3631` | `#2F5544` |
| Strong line (fields) | `#7D8B82` | `#7D8F85` | `#7F9F8F` |
| Edge (buttons, chips, options) | `#C3CEC6` | `#4A5A52` | `#5B7D6C` |
| Ink | `#131A16` | `#EEF2EE` | `#F5F6F1` |
| Muted ink | `#56635B` | `#A9B7AE` | `#B5C9BD` |
| Primary (button), on primary | `#173F30`, `#FFFFFF` | `#2C7657`, `#FFFFFF` | `#F2B632`, `#1B1503` |
| Link and primary-coloured text | `#173F30` | `#8FD3B3` | `#F2B632` |
| Accent soft, its text | `#DFF0E8`, `#173F30` | `#1D4030`, `#8FD3B3` | `#24503D`, `#F5F6F1` |
| Bar | `#143629` | `#0C1F17` | none |
| Current destination on a bar, its text | `#F5F6F1`, `#173F30` | `#24503D`, `#FFFFFF` | none |
| Headings | Bricolage Grotesque | Bricolage Grotesque | Bricolage Grotesque |
| Body | Inter | Inter | Inter |

Saffron means caution, the avatar and the "new in cookbooks" mark, and cook mode's main button.

### App shell

- Window 64 rem (1024 px) and wider: a dark green side bar of 14.5 rem with the mark and name, the destinations (Recipes, Tonight, Cookbooks, Plan, Menus, Pantry, Shopping), the Cookbooks group, and Admin and the account at its foot. Shopping shows how many items are left to buy. Narrower: a dark green bottom bar with Recipes, Tonight, Plan, Shopping and More as icon over label, padded for the device's safe areas. More opens a menu with Cookbooks, Menus, Pantry, Admin for a server admin, and Account.
- The current destination has `aria-current="page"` and semibold text on a pale ground, so it never relies on colour alone. A recipe page keeps Recipes current.
- Recipe panels follow their container, not the window: from 900 px of content width two columns that share the width 2 to 3, the ingredients (at least 20 rem, kept in view while the page scrolls) and the instructions with the notes under them; tabs (Ingredients, Instructions and, when there are notes, Notes) below. At 1360 px the sidebar leaves about 1120 px, so two columns; at 390 px, tabs with the bottom bar showing. See [ADR 0086](../decisions/0086-ingredients-first-and-one-line-editor.md).
- A "Skip to content" link is the first focus stop and moves focus to `main`.
- The admin pages have bars of their own in blue: a side bar, or on a phone a top bar and a tab bar ([ADR 0186](../decisions/0186-admin-in-blue-with-what-needs-a-look-first.md)).

### Light theme

The light tokens live in `src/web/src/theme.css`, the single source. Role names (ground, surface, bar, sunken, line, ink, muted, primary, on primary, accent soft) are custom properties, so the dark theme gives the same names new values.

- Nuxt UI's solid primary button uses its `primary` colour at shade 500 in light mode (400 in dark mode). We point `--ui-primary` straight at the primary role and `--ui-text-inverted` at on primary.
- Forest scale, 50 to 950: `#F0F8F4 #DFF0E8 #C5E1D4 #A3CCB9 #7DB09A #5B947C #417560 #2B5947 #173F30 #0B291E #041810`. Saffron and neutral (`sage`) scales stay in the theme for Nuxt UI.
- Base radius is 6 px (`--ui-radius: 0.375rem`); Nuxt UI derives its other radii from it. Spacing is Tailwind's default.
- Fonts are self-hosted variable fonts, Latin subset only: Inter and Bricolage Grotesque, both OFL 1.1.

### Control sizes, focus and error colour

- Sizes are custom properties in `theme.css` (`--kf-control` and its siblings) that the wrappers read; none asks what the pointer is. With a mouse a button, field, select or tab is 42 px high, a small button, icon button or chip 34 px. Under `pointer: coarse` a button, field or tab is drawn at 44 px and a chip at 36 px, and `kf-hit` gives every control a tap area of at least 44 by 44 px; a field's label is part of its tap area, and the hit areas of neighbours do not overlap (rows of chips get a 12 px gap on touch). Rows that are the target themselves are 44 px; links are 42 px, or 44 px on touch. Field text is 16 px, because iOS zooms in on a smaller one. Cook mode (`.kf-night`) sets its own sizes, all 44 px, and keeps them with either pointer.
- A button or chip with a text label has a faint outline (`edge`); its label identifies it. A field, select or checkbox has the strong line, which keeps 3:1.
- One focus ring for everything: a 3 px solid outline in the `--kf-focus` token (ink) with a 2 px offset, shown on `:focus-visible` only; on the bars it is pale. It lives unlayered in `theme.css` so it beats Nuxt UI's faint per-component outlines. Segmented options hide the real radio, so the ring is drawn on the whole option instead.
- Error text uses the bad tone's ink (`--ui-error`) so it meets AA; Nuxt UI's default red 500 does not. A delete button is that ink on the pale bad ground.

### Dark theme

- Same role names, second set of values under `.dark` in `theme.css` (the dark column above). The main colour is green, as in the light theme, in two shades: the button's and a lighter one for text. Components have no per-theme branch.
- Type: the dark theme keeps Bricolage Grotesque and Inter, not Manrope, so the two themes feel like one product and no third font ships ([ADR 0012](../decisions/0012-dark-theme-keeps-the-light-type.md)).
- Roles both themes define: `line-strong` (field, select and checkbox boundaries, 3:1 or better), `tone-good`, `tone-caution`, `tone-bad` with `-ink` and `-line` variants for chips (chips use these, never raw palette shades), bar, and accent soft with its ink.
- The theme follows the system (`prefers-color-scheme`) until the user picks System, Light or Dark in the Theme row of the account page. A pick is stored in `localStorage` key `kf-theme`; System removes it. An inline script in `index.html` sets the `dark` class on `<html>` before first paint, so there is no flash. Logic is in `src/ui/theme.ts`, the control is `AppThemeToggle`.
- Contrast: `npm run check:contrast` (after a build, in CI web checks) reads the built CSS, resolves the light theme, the dark theme and cook mode (from `.kf-night` alone), and fails below 4.5:1 for text and 3:1 for the boundaries that identify a control, on every pairing the wrappers use (listed in `scripts/contrast-pairs.mjs`). It first proves it flags a known-bad pair. Exempt: disabled controls and the outlines of buttons, chips and options (the label identifies them). A new foreground/background pairing in a wrapper must be added to that list.
- Lowest ratios when written: light, text 4.93:1 (muted on line), component 3.22:1 (`line-strong` on sunken); dark, text 5.38:1 (delete button under the pointer), component 3.94:1 (`line-strong` on sunken); cook mode, text 4.81:1 (muted on line), component 3.17:1 (`line-strong` on sunken).
- Screenshots: `doc/screenshots/58-dark-theme/` (the earlier look), `doc/screenshots/341-control-sizes-and-colours/`.

### Sign-in screens

- Sign in, register, forgot password, new password, the household invitation and welcome share one layout ([ADR 0183](../decisions/0183-sign-in-at-the-set-table.md)): from 1024 px the dark green with the mark and three dishes on the left and a column of at most 400 px on the right; narrower, a 212 px band above the form, 88 px with the mark alone in a window under 480 px high. The pictures are decoration. Buttons are 54 px and fields 50 px (`kf-entry` in `theme.css`). No navigation: the shell hides it on public and full-screen routes.
- Sign in has one filled button, the passkey, then Google, "Use a password" and "Create an account", which appear together once the server has answered. The password form is `?way=password`, so Back returns. With no passkey support the reason is in words and Google, or else the password, is filled.
- The device keeps the account's id, name and last way, never the email, and then says "Welcome back" with that way and "Sign in another way". Deleting your account on this device removes it; another device keeps the name until someone else signs in there.
- Register is one form: a passkey, or a password after "Use a password instead". A new account going nowhere in particular lands on `/welcome`.
- Offline, also when the browser reports the connection dropped, the ways are off with the reason and "Try again"; they come back once the server has said what it offers.
- Every password field has a "Show password" button.
- The signed-in shell has an account entry: a row with the member's avatar and name at the foot of the sidebar (desktop), or, on a phone, Account under More in the bottom bar, with a round avatar at the top right of Tonight as a shortcut (a suspended household has only a You tab). Each opens the account page, which holds Start page, Theme and Sign out.
- Fields are labelled, an error is tied to its field (`aria-invalid`, described by the message) and focus moves to the first invalid field. A problem that belongs to no field shows as a toast ([ADR 0163](../decisions/0163-toasts-for-what-an-action-led-to.md)). Notices that are not errors, such as "You are offline", use the caution tone and `role="status"`.
- `AppAlert` uses the chip tones, so its text pairs are the chip pairs already checked by `check:contrast`; it adds no new pairing. An alert always has an icon and words, never colour alone.
- Screenshots: `doc/screenshots/568-sign-in/`.

### Cook mode

- Route `/recipes/:recipeId/cook`, shown only with steps. No side bar or tab bar. A wide screen (1024 px up) has an ingredient column beside the step; a narrow one a single column.
- It always wears its own green and saffron tokens and its 44 px control sizes through the `kf-night` scope in `theme.css`, whatever the app's theme; `check:contrast` resolves that scope on its own.
- Get ready comes first: the picture, the title, what is not in the house, the last note, every ingredient with a tick, and "Start cooking".
- One step at a time: a bar per step, a large step number, the group name, the text with linked mentions in bold, that step's ingredients, and what comes next. Back and Next (also arrow and Page keys, and a swipe of 60 px, twice as far across as down).
- The scale is changed in place. The screen is kept on with a wake lock; where it is missing or refused, one quiet line says so. The step and ticks are kept for the session and in `?step=`.
- Timers: times in a step's text are found by code and start from a button under the step. A timer is named by its ingredient, large on its own step and a row on the others; see [ADR 0040](../decisions/0040-cook-mode-timers.md).
- Finish asks "How was it?", then "What is left?"; see [ADR 0179](../decisions/0179-cook-mode-get-ready-one-step-and-how-it-went.md).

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

## Tonight

`/tonight` shows tonight's dinner with its picture, time, people and what the pantry has of it, then the next five days (tomorrow only on a phone), the foods to use soon, what is left to buy and "How was it?" for a recent dinner. With nothing planned it suggests a dish. It shows the kept week with no connection. `/` opens the member's start page: Tonight unless they chose Recipes or Shopping ([ADR 0219](../decisions/0219-a-member-chooses-the-start-page.md)). See [ADR 0174](../decisions/0174-tonight-is-the-first-page.md); screenshots in `doc/screenshots/553-tonight/`.

## The recipe list and the side bar

From 1024 px the side bar lists the 5 cookbooks with most recipes, each with its count, under the main links; each leads to the list filtered by that cookbook. Above the recipes a row of quick filters (All, Can make now, 30 min or less, the most used tag, Never cooked) and what else is chosen, and a Filters button that opens a panel with every filter, its live counts and the order; under 1024 px the row holds only what is on. Each card shows the household's verdicts, and "How was it?" after a recent cook. A recipe is a card: a photo grid from 640 px, rows below. See [ADR 0085](../decisions/0085-side-bar-leads-to-cookbooks-and-tags.md), [ADR 0169](../decisions/0169-green-bars-new-type-and-two-greens.md) and [ADR 0172](../decisions/0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md); screenshots in `doc/screenshots/342-side-bar-and-recipe-list/`, `doc/screenshots/545-colours-type-and-bars/` and `doc/screenshots/549-recipes-list/`.

## Recipe tags

Tags are added in the editor with suggestions from the household's tags, shown as links on the recipe, and used to filter the recipe list beside search; the address carries the chosen tags. The list's tag filter is in the Filters panel, and the most used tag is a quick filter ([ADR 0172](../decisions/0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md)). Targets are 44 px and nothing scrolls sideways at 360 px. See [ADR 0038](../decisions/0038-recipe-tags.md).

## The recipe photo

The recipe view has the photo beside the title, on the right: 4:3 and 15 rem wide from 640 px, an 88 px square below that, cropped to fill, with its blurhash painted behind it, so the first ingredient is on the first screen, and no photo area when there is no photo. Adding, replacing and removing the photo are in the editor, not the reading view, and are sent only by Save. The recipe list shows a 4:3 photo in a grid from 640 px, a 60 px photo in a row below, or a drawn cover. See [ADR 0033](../decisions/0033-recipe-photos.md), [ADR 0171](../decisions/0171-side-panel-undo-on-a-toast-and-drawn-covers.md) and [ADR 0036](../decisions/0036-photo-saved-with-the-recipe.md).

## The recipe page and the editor

From 1024 px half the header is the picture (or the drawn cover) and half is the words on a tint: the cookbooks it is in, the title, prep, cook and when it was last cooked, one line with each person's latest verdict and "Cooked 4 times", a warning for each food an eater must avoid, then Start cooking (the one filled button), Plan, Shop and a menu "More for this recipe" (I cooked this, Edit, Cookbooks, Versions, Download, Print, Delete last). On a phone the picture is on top and Shop is in the menu. What needs a connection is said once in one line. The verdict line opens "How it went", a side panel with every cook, each with a menu (Edit, Delete); "How was it?" is the form for a cook and shows in the same panel. The source and the tags are at the foot of the page.

The ingredients stay in view beside the instructions; the pantry's words and the weight note are under them. Above them is one row: the servings stepper, the units menu and a menu with the factors, "Scale from what you have" and "Scale to your pan"; a scaled recipe says "1½× · Reset" below it. See [ADR 0160](../decisions/0160-one-scale-and-units-row.md). The newest note of a cook is above the steps, a time in a step has a button that starts a timer, and Notes and Nutrition are under the steps. On a narrow page these parts are tabs. See [ADR 0173](../decisions/0173-the-recipe-page-and-how-it-went.md); screenshots in `doc/screenshots/551-recipe-page/`.

Cookbooks are books on a shelf: a band in the cookbook's colour with its name, and the picture of one of its recipes. A cookbook page has the book, the name and who has it on a tint, Add recipes as its one filled button, Share and a menu; a section is named where it stands. Adding recipes, one recipe's section, order and cover, and sharing are side panels. See [ADR 0182](../decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md); screenshots in `doc/screenshots/569-cookbooks/`. Versions is a ruled list with Restore this version in a menu on each row.

Menus are cards for the days coming up, each with its dishes' pictures and names, and rows for past ones. One menu has its name, day and who it is for on a tint, then from 1024 px a row per dish with a bar that ends at the serving line, and narrower the same times as a list. On the day a band says what comes next. A dish changes in a side panel, dishes are added in another, and New menu and Edit are a third. See [ADR 0190](../decisions/0190-menus-as-cards-and-bars.md); screenshots in `doc/screenshots/586-menus/`.

The editor looks like the recipe page. A bar at the top has "Edit recipe" or "New recipe", the count of changes, Undo, Cancel and Save. The title, Makes, Prep, Cook, Total and the tags are fields in place; ingredients, steps and notes are rows that open one at a time, and Escape or Done closes the open one. Undo (also Ctrl or Cmd with Z) takes back one change at a time, the photo too. An imported line to check is marked with what the source said and "Looks right". A new recipe starts with one blank line open and offers Link, Photo and Paste. Ingredients are beside instructions from 860 px of form width, else one column. See [ADR 0180](../decisions/0180-the-recipe-page-is-the-editor.md); screenshots in `doc/screenshots/565-recipe-editor/`.

## The shopping list and the pantry

The shopping list shows what is left to buy, by type (Produce, Dairy, Meat and fish, Bakery, Cupboard, Drinks, Other) or by dinner (a group per recipe with its next planned day, then everything else). From 1024 px the choice stands beside the title; on a phone it is in the menu "More for the shopping list", with the units and Empty the cart. A row is a checkbox, the name over its recipes or "Low in the pantry", the amount and "…". The row ticks the thing, which goes to "3 in the cart"; "…" opens a panel with the amount to buy, what it is for, "We have it already" and "Take it off the list". Put them away is a panel with a place for each thing, and empties the cart. Chips offer foods the pantry has low or out. On a phone the cart and the add field are docked above the tab bar. See [ADR 0177](../decisions/0177-the-shopping-list-by-type-or-by-dinner.md); screenshots in `doc/screenshots/559-shopping-list/`.

The pantry header is the title with the number of foods, one field "Add a food" (with "Put in" when there are two or more locations), From a photo and a menu "More for the pantry" (Add a location, Manage locations). A row is the name, the amount, a state button (Have outlined, Low saffron, Out red) and a menu "More for Peas" (Set amount, Move to each other location, Remove from the location). Locations are a grid at least 18 rem wide. Rows are at least 44 px high. See [ADR 0087](../decisions/0087-shopping-and-pantry-in-one-line-rows.md); screenshots in `doc/screenshots/344-shopping-and-pantry-lists/`.

## The week plan

The heading is the week ("21 to 27 December"; the year only when the week is not wholly in this year) with arrows for the week before and after, and "This week" when another week is open. Suggest a dinner is the one filled button, then "More for the plan" (Menus, Calendar feed), with Add to shopping between them below 1280 px. On a phone Suggest is an icon, and Add to shopping and This week are in the menu. From 1024 px the days are seven equal columns; narrower, a row per day.

A meal is one button (picture, name, time and scale; an icon for the picture when it has no recipe) that opens its panel. Under it only what there is to say: who eats, a note, a box per person with foods they do not eat, and "How was it?" after its day. An empty day is a dashed "Add a dinner". Add a meal is a side panel of recipes with Leftovers, Eating out and Something else at its foot; only Something else asks a question, what it is.

"Pick a dinner" at the foot is a shelf of recipes not in the week, with the chips All, Have it all and 30 min or less. A card is pressed and then a day or a meal, or dragged with a mouse; on a dinner still to come it swaps, elsewhere it adds. Each has Undo.

The meal's panel holds who is eating, the food warnings in full, how much to cook, what to buy and the note, saved as they change, then Start cooking, Plan leftovers, See the recipe, Move and Remove. Suggest a dinner is the same panel: days, eaters, time and pantry, and up to three dishes a day to add. Offline the plan reads the kept week and changes are off.

From 1280 px the shopping list stands beside the week with the week's things on it, a plus on each that is not on the list yet, "9 things to put on the list", what a held recipe adds ("Adds 1 thing") and Choose what to buy. An open panel takes its place and has one line of it at the foot. Narrower, a row under the heading says how many things are to put on the list. "Shop for this week" is a panel with the dinners and the things they need, each with a tick.

See [ADR 0175](../decisions/0175-the-week-plan-has-a-shelf-and-a-panel.md) and [ADR 0176](../decisions/0176-the-list-beside-the-week.md); screenshots in `doc/screenshots/555-week-plan/` and `doc/screenshots/557-week-adds-to-list/`.

## The account page and import

The account page is people first: "Who you cook for" shows each person with their colour and what they do not eat, three across, one on a phone. Under it "Your home" (Household, Your data, Photos and files, AI this month) and "You" (Ways to sign in, Connected apps, Start page, Theme) are rows with their values, then the quiet delete buttons. No button on the page is filled. A person or a row opens one side panel, beside the page from 1280 px; a form stands in its panel, and dialogs only ask yes or no, except the two that delete the account or the household: they ask for the email or the name typed, and may ask to sign in again. A name saves as it is left, and a food taken off has Undo. See [ADR 0187](../decisions/0187-account-people-first-and-rows-that-open-panels.md); screenshots in `doc/screenshots/577-account/`. The Start page row saves as it is pressed and is off with no connection ([ADR 0219](../decisions/0219-a-member-chooses-the-start-page.md)); screenshots in `doc/screenshots/649-start-page/`.

Import is one box for a link, text, a photo or a file, with its notes behind an info button; what is not saved yet is rows that say what waits, each with one button and a bin; choosing among a document's recipes and the browser button are side panels ([ADR 0181](../decisions/0181-one-box-to-bring-in-a-recipe.md)). Sign-in, register and consent have one filled button each. See [ADR 0089](../decisions/0089-account-and-import-in-rows.md); screenshots in `doc/screenshots/346-account-import-sign-in/`.
