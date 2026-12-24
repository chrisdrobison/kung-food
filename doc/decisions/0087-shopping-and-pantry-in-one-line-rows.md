# 0087: Shopping and pantry are lists of one-line rows

Date: 2026-12-16. Status: accepted.

## Context

Epic 340, issue 344. After [0086](0086-ingredients-first-and-one-line-editor.md) the shopping list and the pantry were still stacks of controls. A shopping row showed a checkbox, the text, the amount, the recipes with a button each and Delete; the page had a segmented control for units, a weight note, a sentence for an empty list and one for "Your changes were sent". Each pantry location had its own add field and its own "Nothing here yet", each stock a row of buttons, and a household with no location got a sentence and a form. A food put in the wrong place had to be removed and added again.

## Decision

1. **The shopping header** is one line from 1024 px: the title, "3 of 14 checked" (nothing when the list is empty), an info button "About estimated weights" (only when an item has an estimated weight), the field "Add an item" with the filled **Add**, and a menu "More for the shopping list". The menu has Show metric units or Show US units, **Put checked in pantry** (only when a checked item is a food) and, last, **Clear checked** (only when something is checked). Below 1024 px the field and Add go on a second line. The units choice is in the menu, no longer a segmented control.
2. **A shopping row** is a checkbox, the name (it wraps and is never cut), the recipes in small muted type (one line, cut to the space left, at least 4 rem), the amount and a menu "More for flour" with "Remove Shortbread from the list" for each recipe (which takes off all that recipe added, as before) and, last, Delete. The whole row except the menu is the checkbox's tap area, so the amount and the empty part of the row tick the item. Offline, Delete works and the recipe removals, Put checked in pantry and Clear checked are disabled; one line says so. Aisles are in one column, two from 1024 px and three from 1536 px, and an aisle is not split.
3. **The pantry header** is the title with the number of foods, one field "Add a food", **From a photo** (a camera icon under 1024 px, only when a model is offered) and a menu "More for the pantry" with Add a location and Manage locations. With two or more locations the field has "Put in", a select that starts at the location last used on the device. After a food is added the field is empty and has focus, and a muted line "Added Peas to Freezer." (a `role="status"`) stays until typing resumes.
4. **A pantry row** is the name, the amount, a state button and a menu "More for Peas". The state button reads Have (outlined), Low (saffron) or Out (red), is named "Peas: Low" and opens a menu of the three states with the current one checked. The menu has Set amount or Change amount, "Move to X" for each location that does not hold the food and, last, "Remove from Freezer". Locations are a grid of columns at least 18 rem wide, as many as fit, and the foods start at the top.
5. **Move.** `PUT .../pantry/stock/{stockId}/location` with the target location moves a stock, keeping its state and its amount; it goes last in the target. The rule is `PantryRules.MoveStock`. A food the target already holds is `pantry-food-already-stocked` (409); another household's stock or location is the same refusal as one that does not exist; moving to the location it is in changes nothing, raises no version and sends no notice.
6. **With no location** the pantry is the field "New location" and the button "Add a location", with no sentence. With locations, Add a location opens a dialog from the pantry menu. **Manage locations** is one line per location with a menu "More for Freezer": Rename, Move up, Move down and Remove. A rename's Save is a secondary button and Done is the one filled button; the question before removing a location that holds stock stays.
7. **Sizes.** A row is 38 px high with a mouse and at least 44 px on a touch screen (`--kf-row`), and every control has a tap area of at least 44 by 44 px on a touch screen.
8. **Focus after a row goes** moves to the next row's menu in the same list (in the pantry, the same location), else to the previous one, else to the add field.
9. **Words.** Cut: the description and "Scaled by" in the Add to shopping dialog, "Checked foods go in as have." in the sheets that put foods in the pantry, the empty-list sentence, "Your changes were sent", the pantry's explaining sentence with no location and "Nothing here yet". "This recipe has no ingredients." stays. The weight note is in the info popover.

## Why

1. A list of forty rows is read down one column, and the things done to a row all sit in one menu named for it.
2. A move keeps what the member said about the food; removing and adding again lost the state and the amount.
3. One add field for the pantry takes one decision (which food) and asks for the other (where) only when there is a choice.

## Costs accepted

1. The units choice, Put checked in pantry and Clear checked take a menu choice first.
2. The state of a food takes two taps (the button, then the state).
3. A new food goes to the location shown under "Put in", so a member who does not look adds it to the last one used.
4. The pantry's menu is disabled offline, as every pantry change is.

## Not chosen

1. **A food field in every location.** A column of fields repeats the same control and gives a household with five locations five places to type.
2. **The amount and the recipes on a second line.** It doubles the height of every row with a recipe or an amount.
3. **Removing and adding again instead of a move.** It lost the state and the amount, and two commands left a food in no place if the second failed.

Added later: see [0165](0165-pantry-add-box.md): the add field has its own line under the header, and location chips replace "Put in".

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): Put checked in pantry is offered whenever something is checked.

Added later: see [ADR 0177](0177-the-shopping-list-by-type-or-by-dinner.md): a shopping row has two lines and opens a panel, and ticked things are in a cart.

Added later: see [ADR 0178](0178-the-pantry-with-use-first-and-a-panel.md): a press on a pantry row's state steps it, and the row's menu is a side panel.
