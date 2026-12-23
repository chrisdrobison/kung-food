# 0084: A denser look: control sizes follow the pointer, and both themes are green

Date: 2026-12-15. Status: accepted.

## Context

Epic 340, issue 341. An audit of the running app found that the first recipe starts 61% of the way down a desktop window and 84% down a phone, that every button is 44 px high and drawn at the same weight, and that a pantry row takes 179 px. [The UX plan](../plans/07-ux-design.md) asked for 44 px at every width and said a denser desktop would need an override. Five directions were drawn and the owner picked one.

## Decision

1. **The look.** Forest green, Space Grotesk and Inter stay. Saffron means caution only: the bars under titles and beside the current destination go. The current destination is bold on a soft green ground.
2. **Control size follows the pointer** (`pointer: coarse`), not the width of the window, so a tablet keeps finger sizes. With a mouse a button, field, select or tab is 34 px, a small button, icon button or chip 28 px. On touch a button, field or tab is drawn at 40 px and a chip at 32 px, and the area that answers a tap is at least 44 by 44 px. A field's label is part of its tap area.
3. **The sizes are custom properties** in `theme.css` (`--kf-control` and its siblings), read by the wrappers in `src/web/src/ui/`. No wrapper asks what the pointer is.
4. **Cook mode keeps its sizes and its amber.** Its scope sets its own values, because it is used from a distance and with messy hands.
5. **Both themes have a green primary colour.** The dark theme is green on near-black; amber is cook mode's alone.
6. **Row actions go in a menu** (`AppMenu`), destructive ones last, and a screen has one filled button. This change adds the wrapper; each screen adopts it in its own slice.
7. **A boundary has to reach 3:1 only where it is what identifies the control**: a field, a select, a checkbox. A button, chip or option with a text label is identified by its label, so it has a faint outline and the contrast check does not hold its outline to 3:1 ([WCAG 1.4.11](https://www.w3.org/WAI/WCAG22/Understanding/non-text-contrast.html)).

[ADR 0012](0012-dark-theme-keeps-the-light-type.md) still holds: both themes share their type.

## Why

1. WCAG 2.2 asks for 24 px at level AA and 44 px at AAA. Apple's 44 pt is the area that answers a tap, not the size drawn. GitHub's Primer draws the same line between fine and coarse pointers.
2. Width is a poor sign of a finger: a tablet can be wider than a laptop window.

## Costs accepted

1. Row actions take one more tap.
2. A laptop with a touch screen reports a fine pointer, so a finger there gets the mouse sizes, which still meet AA.
3. A faint outline is hard to see for someone with low vision; the label and, on a filled button, the colour carry it.

## Not chosen

1. **Precision**, a dense grey tool. Only its side bar with cookbooks and tags was liked, and the next slice builds that.
2. **Calm**, the same with more space. It shows fewer recipes.
3. **Cookbook**, large photos and serif titles. It reads as a food blog.
4. **Material Design.** It would replace the brand without adding density.
5. **Sizes by window width.** See Why 2.

Added later: see [0169](0169-green-bars-new-type-and-two-greens.md) for the new colours, heading font, control sizes and cook mode's green.
