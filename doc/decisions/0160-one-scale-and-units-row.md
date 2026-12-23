# 0160: One row for servings, units and scale on the recipe page

Date: 2026-12-21. Status: accepted.

## Context

The ingredients panel began with four rows of controls: units, servings, the factors and two scaling buttons. With the header above them, the first ingredient was 584 px down an 844 px phone screen. Servings and scale were also shown three times (the facts, the servings field, the factors), and every recipe started in US units.

## Decision

1. **One row** above the ingredients: the servings stepper, a units menu and a menu "More ways to scale" with ½×, 1×, 2×, 3×, "Scale from what you have" and "Scale to your pan". A recipe whose yield has no amount has a **Scale** button with that menu in place of the stepper.
2. **Units are one choice of four**: US, Metric, Grams, Ounces. What is stored is unchanged (a view, and grams or ounces for the weight view).
3. **A scaled recipe says so** under the row, "1½× · Reset", at any factor but 1×, because the scale is kept for the recipe and a forgotten 2× spoils a dinner. Reset gives focus to the menu button.
4. **The facts leave out a yield the stepper shows.** A range ("4 to 6 servings") and a yield in words stay, since the stepper has only the low end or is not there.
5. **A recipe with no choice of its own starts in the units last chosen on the device**, for any recipe. A change of scale alone does not set them. A shared recipe starts in them too, and still keeps nothing.
6. **The note about estimated weights** is a line under the ingredients, not an info button.
7. **Cook mode** keeps its Scale sheet with the factors and both buttons in view; only its servings field is the new stepper.

## Why

1. The first ingredient is now 368 px down the same phone, and six lines are whole above the tab bar where four were.
2. Servings is the control most likely to be used, so it stays one tap and the amounts change in view. The rest is one tap further away.

## Costs accepted

1. A factor takes two taps instead of one.
2. Below 320 px of panel width the stepper shows the number without its unit, and a long unit is cut short. Its accessible name is whole.

## Not chosen

1. **One button that opens a sheet with everything.** Calmest, but servings takes an extra tap and the sheet covers the amounts it changes.
2. **Servings in the header.** On a wide screen the header scrolls away while the ingredients stay.
3. **The row pinned above the tab bar.** Two stacked bars on every phone screen, for about one more line.

Added later: see [0173](0173-the-recipe-page-and-how-it-went.md): the row stays, but the picture above it leaves about three ingredients above a phone's tab bar.
