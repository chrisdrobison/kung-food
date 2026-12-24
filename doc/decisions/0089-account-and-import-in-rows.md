# 0089: The account page and import are lines and rows, not boxes

Date: 2026-12-16. Status: accepted.

## Context

Epic 340, issue 346, the last of six. After [0088](0088-the-week-at-a-glance.md) the account page was still ten boxes, each with a heading, an explanation and its own buttons: the household, the people who eat, the foods each of them does not eat as a second box, the ways to sign in, the connections, Connect Claude, the theme, model usage, the data. Several had a filled button each, row actions were spelled out ("Remove Google sign-in", "Revoke", "Discard"), and many sentences said again what the heading or the control already said. Import, sign-in, register and consent had the same habits on a smaller scale.

## Decision

1. **One layout piece.** `AccountSection` is a heading, an optional info button and a body, divided from the next by a line, with no box. The page is at most 55 rem wide. From 1024 px the heading is a 12.5 rem column to the left; narrower it is the heading above the body. `AccountRow` is a name, a value and an action, and the page and its sections are built of them. One DOM serves both widths.
2. **No filled button on the page** while nothing is being typed. The actions are an icon button (rename the household), a menu "More for {name}" (Foods, Rename, Remove; Remove for Google; End connection; Revoke), a quiet button (Add someone, Make a token) or a secondary one (Link Google, Download, Bring in). **Sign out** is secondary, in the header. A filled button appears only in an open form (3) or a dialog.
3. **One inline form at a time.** Renaming the household, adding someone and renaming someone open a one-line form in the row with Save (or Add) and Cancel; opening one closes the other. Cancel and removing return focus to the control that opened them.
4. **People and foods are one section.** A person is one row: name, the foods in one line ("Allergy: peanut, cashew · Does not eat: mushroom"), a menu. "Foods {name} does not eat" opens a dialog in which each change is saved at once and the row's line follows; closing it returns focus to the row's menu button.
5. **A made token stays on the page.** It is shown, with the server address and the command, above the list of tokens until the page is left, in a green block with "It is shown only now, so copy it." The dialog that made it closes. The token is never in a dialog, so closing a dialog by Escape or a click outside cannot lose it.
6. **Import.** The heading has an info button holding "Nothing is saved until you have reviewed it." and the formats and limits. The field has its one filled button, Import, at its right (under it on a phone); the page has no Cancel. The queue is one row for each import, with a menu "More for {name}" holding Discard. A document of several recipes has one bar (Import the selected recipes filled; Select all and Clear secondary, Discard quiet), and each recipe is one row with its counts beside the name and its first lines on one cut-off line. "Import it all as one recipe" has its reason behind an info button.
7. **The source panel** has no box. Its method line says only what a member cannot see elsewhere: that AI read the page or the scan, and only on a draft with no notice that AI can be wrong, because `needsAiReview` is not true for every AI-read draft (a page read by AI that then gave no part of the draft has none). The host line, JSON-LD and the other jargon are cut.
8. **Sign-in, register, consent, home and about.** One filled button each; the explanation under the sign-in and register headings is cut. Consent still says who asks, that the name an app gives itself proves nothing, where you go back to and what it may do. Home and About lose their boxes and use a secondary button.
9. **Words.** Cut: what a heading, a label or a control already says ("Linked {date}", "Up to N characters", "From the file.", "Copied from the page at {host}", "You can still save this one.", "A recipe was saved from this import.", "Every recipe found has been chosen.", "Only apps this server knows may ask."). Kept: anything about safety, privacy, a consequence or why something is off (the offline reasons, "It is your only way to sign in", what a permission lets a token do). Wrappers gained `hideLabel` on `AppSelect`, `inRow` on `AppFileInput` and `focusAfterClose` on `AppDialog`, each on the gallery.

## Why

1. The account page is visited rarely and read for one thing. Boxes and a button on every row make every thing look as important as the next.
2. A row with its action in a menu is the pattern the recipe, shopping, pantry and plan already use, so the member learns it once.
3. A secret shown in a dialog is lost by one stray click; on the page it stays until the member leaves.

## Costs accepted

1. Remove, Rename and Foods are one tap further away than a visible button.
2. The foods are not all visible on the page: the row says them in one line, and the dialog has the whole list.
3. A long name or a long list of foods wraps in its column, so that row is taller than one line.

## Not chosen

1. **Separate sections for people and for foods.** The same people twice, and the reason someone is listed under foods had to be explained.
2. **The made token inside the dialog.** See Why 3.
3. **A Cancel button on the import page.** The page leaves by the side bar; a button that does the same thing is one more thing to read.

Added later: see [0181](0181-one-box-to-bring-in-a-recipe.md): the import page is one box, rows with one button and a bin, and two side panels.

Added later: see [0185](0185-account-people-first-and-rows-that-open-panels.md): the account page shows people first, and the rest in rows that open one side panel.
