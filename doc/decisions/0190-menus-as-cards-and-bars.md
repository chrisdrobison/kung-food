# 0190: Menus are cards, and one menu is bars that end at serving

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 586, a slice of [the design upgrade](../plans/12-design-upgrade.md). A menu showed its dishes and its timeline as two lists, a dish added from it was made once whoever was coming, and times were on a 24-hour clock. It changes [0156](0156-menus-with-a-timeline.md).

## Decision

1. **A menu may say how many people it is for**, 1 to 100 (`menu-people-invalid`). A new one starts at 4.
2. **A dish added with no scale serves them**: the people divided by the low end of the recipe's yield, exactly, when the yield counts servings (no unit, or servings, portions, persons or people). Otherwise, or when the result is out of a scale's bounds, 1.
3. **Dishes follow the people.** A change from one number to another rescales each dish that served exactly the old number. A dish with another amount keeps it.
4. **The list is cards** for menus coming up, each with its dishes' pictures and names, who it is for and when the first is begun, and rows for past ones.
5. **A menu is a row per dish with a bar that ends at serving**, light while got ready and darker while cooked, from 1024 px; narrower, the same times as a list in order. The server's timeline is the only source of times.
6. **A recipe with a cook time and no longer total** has one entry, start cooking, not a start beside it.
7. **On the day** a band says what comes next and passed steps are muted. They get no tick: nothing records that they were done.
8. **Menus show a 12-hour clock.**
9. **A dish changes in a side panel** that saves by itself, with Undo after taking it off. Adding dishes is a panel that stays open.

## Why

1. A holiday menu is planned around a number of guests; setting each dish's scale by hand was the slow part.
2. Bars show at a glance which dishes overlap, which two lists did not.
3. A tick would say a step was done when only its time had passed.

## Costs accepted

1. A recipe with only a total time is drawn as getting ready, though some of it is cooking.
2. Bars do not grow when a dish is made bigger, and say nothing of a shared oven.
3. The list of menus reads the household's recipes and photos.
4. Changing the people rescales only dishes that served exactly the old number, so one set by hand to that number changes too.

## Not built

A "Ready at" time per dish, dragging a bar, shopping for a menu, using a past menu again, ticking off a step, reordering dishes.
