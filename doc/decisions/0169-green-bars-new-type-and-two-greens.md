# 0169: Green bars, a new heading font and two greens in the dark theme

Date: 2026-12-23. Status: accepted.

## Context

Epic 543, issue 545, the first slice of [the design upgrade](../plans/12-design-upgrade.md). The owner liked the drawings in [doc/design](../design/README.md). Every later screen stands on their colours, type and bars.

## Decision

1. **The look.** A white page with quiet green tints in light, near-black green in dark, and dark green bars with the current destination on pale green. The values are in `src/web/src/theme.css`.
2. **The dark theme has two greens.** The button is `#2C7657`. Text and links are `#8FD3B3` (`--kf-link`, which every `text-primary` utility uses, while `bg-primary` stays the button). A tab's underline and a radio's dot use it too.
3. **A quiet box inside a dark panel is `#26312C`**, one step lighter than the panel.
4. **Secondary buttons, chips and options have their own outline** (`--kf-edge`).
5. **A delete button is dark red on pale red.**
6. **Sizes.** With a mouse a button, field or tab is 42 px and a small button or chip 34 px. On touch a button or field is 44 px and a chip 36 px. Cook mode keeps its sizes.
7. **Type.** Headings are Bricolage Grotesque in both themes, with its weight and optical size axes: page titles 800, at 30 px and from 1024 px 36 px, other headings 700. Inter stays for the rest. Space Grotesk leaves the app.
8. **Cook mode** is green with saffron for its main button, in both themes.
9. **The side bar loses its Tags group.** Tags are in Filter, and in the phone's chip row as before.
10. **Shopping shows how many items are not ticked**, in the side bar only. The shell reads the list quietly: it sends changes that wait, shows no error, and follows live notices and the offline copy. A phone does not read it.
11. **The phone keeps its You tab** until Tonight arrives.

## Why

1. `#2C7657` reads only 3.3:1 as text on the dark page and 2.9:1 on a panel.
2. The panel's own colour would make a box inside it, and the marked row of a list, invisible.
3. White on the dark theme's light red could not be read.
4. One heading font in both themes keeps [ADR 0012](0012-dark-theme-keeps-the-light-type.md)'s reason: no layout shifts with the theme.
5. Filter already holds every tag, and the drawings keep the side bar to cookbooks.
6. The count is a plain number, so it can be told from the mark for what is new in cookbooks.

## Costs accepted

1. A desktop visit reads the shopping list once more.
2. A tag is one step further away on a desktop.
3. Larger controls and titles show a little less. On a 390 by 844 phone the first recipe now has to start in the top quarter, not the top fifth.
4. In the dark theme a filled control (a chosen chip or option, a ticked box) stands 2.9:1 from a panel. Its text or tick reads 5.5:1.

## Not built

Tonight, red for Start cooking and step numbers, colours for people, admin's blue and side bar, and the layout of any screen. Each is a later slice of [plan 12](../plans/12-design-upgrade.md). The public cookbook page and the documentation site keep the earlier look.

Added later: see [0174](0174-tonight-is-the-first-page.md). Tonight is built, and Start cooking there is orange.
