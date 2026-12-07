# UX and visual design

Status: direction chosen 2026-12-06; remaining screens not yet designed.

Mock-ups: https://claude.ai/artifact/Te3FPQ1fXSwoW2atW5vnfP (a design canvas, private to the owner's account). Each direction shows the same recipe page on desktop plus a different phone screen.

## Layout principles, whichever direction wins

1. **Desktop shows three things at once**: ingredients, method, and context (photo, verdicts, pantry fit, this week). Nothing is hidden behind tabs that fits on screen.
2. **Phone uses tabs within a recipe** (Ingredients, Method, Notes) and a bottom bar for the four places you go while standing in a kitchen: Recipes, Plan, Pantry, List.
3. **Ingredient groups are visible structure**, with a heading per group and steps labelled by the group they belong to.
4. **Scale and unit controls sit on the ingredient panel**, not in a menu: half, one, double, a custom factor, and "scale by ingredient".
5. **Pantry status is on every ingredient line**: have, substitute available, buy. Status is a labelled chip, never colour alone.
6. **Cook mode is its own full-screen layout**: one step in large type, the ingredients for that step, timers, screen stays on.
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

Still to settle: whether the dark theme keeps Manrope or uses the light theme's type so the two feel like one product. Market's large title band remains a candidate for cookbook covers and public share pages.

## Screens still to design

1. Recipe editor with grouped ingredients.
2. Import review (source beside draft).
3. Week plan on desktop.
4. Pantry and photo capture confirmation.
5. Shopping list in store mode.
6. Library and search results.
