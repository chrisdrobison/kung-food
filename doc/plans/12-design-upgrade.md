# Design upgrade

What the drawings in [doc/design](../design/README.md) mean, what each slice builds, and what must not get lost. The owner liked the drawings on 2026-12-23; the work is epic 543. What is built is in [the roadmap](08-roadmap.md). Until a screen is rebuilt, [07](07-ux-design.md) describes it.

## The look

| Role | Light | Dark |
|---|---|---|
| Page | `#FFFFFF` | `#111714` |
| Tint (page headers, quiet boxes), dark also panels | `#F1F4F0` | `#1C2521` |
| Side bar and phone tab bar | `#143629` | `#0C1F17` |
| Current destination, its text | `#F5F6F1`, `#173F30` | `#24503D`, `#FFFFFF` |
| Ink | `#131A16` | `#EEF2EE` |
| Muted ink | `#56635B` | `#A9B7AE` |
| Line | `#DFE5DF` | `#2B3631` |
| Field edge | `#7D8B82` | `#7D8F85` |
| Main button | `#173F30` | `#2C7657` |
| Links and green text | `#173F30` | `#8FD3B3` |
| Start cooking, step numbers | `#C2401C` | `#C2401C`, text `#F59A76` |
| Caution, its text | `#FFEFC9`, `#6E4300` | `#453411`, `#F2C879` |
| Out and delete, its text | `#FDE4E2`, `#8F1818` | `#4D2220`, `#FFAAA3` |

Cook mode has one look in both themes: ground `#0F261C` and `#163627`, text `#F5F6F1`, saffron `#F2B632` for the main button. Admin swaps the green for blue: `#17344E` side bar, `#1F4E74` buttons, `#E1EDF6` tint.

Type is Bricolage Grotesque for headings (OFL, `@fontsource-variable/bricolage-grotesque`) and Inter for the rest.

## Rules for every screen

1. **The food is the largest thing on the screen.** The dishes in the drawings stand for the household's own photos. Check each screen with real, uneven photos and with none.
2. **A side panel** is for looking something up or a short form, with the page still in view. On a phone it comes from the bottom. A small centred box is for yes or no. A full page is for what you stay in. Never a panel on a panel.
3. **One filled button** on a screen, as today ([ADR 0084](../decisions/0084-control-sizes-follow-the-pointer.md)).
4. **Undo instead of a question** where the change can be undone. It is an action on the toast ([ADR 0163](../decisions/0163-toasts-for-what-an-action-led-to.md)), not the line drawn in the page.
5. **The pantry says Have, Low or Out.** An exact amount is optional and never shown by default.
6. **The app never asks for an aisle** and never shows the word.
7. **Nothing is lost.** A drawing shows the common case. What the app does today and the drawing leaves out stays, in the "…" menu or a panel. So do the offline, loading, empty and failed states. "Keep" below lists what is easy to miss.
8. **Sizes stay tokens.** The drawings use 42 to 46 px controls. The first slice changes the values in `theme.css`; wrappers still read them.

## Rejected by the owner

Do not bring these back: big colour-blocked tiles, a history table at the foot of a recipe, a boxed verdict card at the top of the phone recipe, listing exact pantry amounts, a field for an item's aisle, a slogan on the sign-in picture.

## Slices

One pull request each. **New** needs new API or stored data. **Keep** is what the drawing leaves out. **Changes** names accepted ADRs the slice must replace in part, with an ADR of its own. Each slice checks these lists against the code before it starts: they came from reading, not from running the app.

### First: what everything stands on

1. **Colours, type and the shell.** Tokens in both themes, the new heading font, the green side bar and tab bar, the count on Shopping. Keep: "new in cookbooks" marks, the Admin link, deletion notices, the suspended screen, the skip link, a way to Account, Cookbooks and Menus on a phone. Changes: 0012 and 0084 (heading font), 0085 (the side bar loses its Tags group; tags move to Filters).
2. **Side panel, Undo and covers.** One wrapper that is a right panel on a desktop and a sheet on a phone, an action on a toast, and the drawn cover for a recipe with no photo. All on the `/ui` gallery.

### Then: every day

3. **Recipes list.** Cards with each person's last verdict, quick filters, the Filters panel with live counts. New: verdicts on the list item. Keep: order by fewest to buy and by use-by date, where a search matched, renaming a tag, the four ways to add. Changes: 0085, 0090 (a filter, not only an order).
4. **Recipe page and cook history.** Large picture, one quiet line of verdicts that opens the history panel, last time's note above the steps, a timer button on a step. Keep: printing, versions, nutrition, food warnings, comments, source, the other ways to scale, linked recipes, edit and delete of a cook. Changes: 0086, 0153, 0160.
5. **Tonight.** The new first page: tonight's dinner, the rest of the week, what to use soon, what to buy, how the last one went. Not drawn, settle in the issue: nothing planned, two meals in a day, leftovers, offline.
6. **Week plan.** The shelf of dinners, drag or tap to place, the dinner panel, Suggest in a panel. Keep: leftovers, notes, several meals in a day, suggesting several days with wishes, the calendar feed, skipped meals. Changes: 0088.
7. **What a week adds to the list.** The live list beside the week, and choosing what to buy. New: a preview of the merged list that changes nothing, and leaving out single items. The sums stay on the server (hard rule 8). Changes: 0052.
8. **Shopping list.** By type or by dinner, the cart, putting it away. New: changing an item's amount. Keep: the unit choice, `~` on estimates, taking a recipe off the list, dropped changes. Changes: 0048, 0087.
9. **Pantry.** "Use these first", one tap to change a state, the food panel. New: which recipes use a food. Keep: receipt, barcode, locations, own items. Changes: 0087, 0165.
10. **Cook mode.** Get ready, the step, named timers, "How was it?", "What is left?". Keep: units, factors and pan, step groups, "taste and adjust", the screen-awake warning, keys. Changes: 0039, 0104.

### Then: making and keeping

11. **Recipe editor.** The recipe page is the editor: click a line to type in it, Undo for every change, lines to check after an import. Marking the line on the original photo is left out: nothing records where a line was read. Keep: linked recipes, yield range, the save conflict, field errors, `@` links, photo crop. Changes: 0086.
12. **Import.** One box for a link, text, a photo or a file. New: how many lines or recipes wait, on the queue. Keep: Drive, sharing to the app, retry with AI, limits and refusals.
13. **Cookbooks.** The shelf of covers, sections named in place, add, move and share in panels. New: a cover picture and colour, who a book is shared with, "these are different" remembered. Keep: withdrawing a link, changing a role.
14. **Shared cookbook.** What's new and comments in panels, save a copy from the list. New: comment counts and our food warnings on the list, whether we already saved it. Printing one is left out. Keep: source, notes, units, choosing the household when joining.
15. **Public page.** The same look, drawn by the server with no script ([ADR 0097](../decisions/0097-a-public-page-for-a-cookbook.md)), so the drawn servings buttons are left out. New: the time on a card. Keep: notes, source, the page for a dead link.
16. **Menus.** Cards, and bars that end at the serving time. "Ready early", "Shop for it" and "Use again" are slices of epic 501 and use these drawings. Keep: the exact scale when a recipe has no servings. Changes: 0156 (what the timeline shows).

### Last: the edges

17. **Sign in.** The set table, one main button, the way used last time remembered on the device. Keep: no passkey support, hiding what the server does not offer, refused and dead invitations, the consent page (not drawn).
18. **Account.** People first, the rest in rows that open panels. Keep: switching household, stepping down as owner, open invitations, tokens and what they may do.
19. **Admin.** Blue, what needs attention first, one panel for each household or account. Keep: paging, who made an invite, signing in again **with a password** (the drawing shows only a passkey and Google).

## Order

1 and 2 come first. The rest can go in any order after them; this order puts what is used every day first. 5 is easier after 4, and 7 needs 6.
