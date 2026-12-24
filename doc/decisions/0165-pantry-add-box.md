# 0165: The pantry's add box: results that float, restock, Enter and undo

Date: 2026-12-22. Status: accepted.

## Context

Issue 530. "Add a food" sat in the pantry header. Its results pushed the pantry down, hid foods the household already held, showed the location only once text was typed, ignored Enter and lost the text when a save failed.

## Decision

1. **The add box has its own line** under the header. With two or more locations it has a row of chips labelled "Add to", always shown, with one chosen. The choice is remembered on the device.
2. **From 768 px the results float** over the pantry. They close on Escape, on focus leaving the box and on a press outside it. Nothing under the box moves.
3. **Under 768 px the box fills the screen** while its field is in use. It is the same input element, restyled, and it stays for the next food. Done, Escape and focus moving elsewhere close it. Focus set by the app does not fill the screen; a tap or typing does.
4. **Every food found is listed.** One the chosen location has at Low or Out offers Restock, which sets it to Have. One it has at Have says "Already here". One held elsewhere says where. Else a match through another name says which.
5. **Enter** picks the active row. The food named exactly by the text is active from the start, and no other. Enter pressed before the results arrive waits for them.
6. **Every add and restock can be undone.** On a wide screen the toast has Undo, stays 8 seconds and replaces the last one. In the full screen it is one line under the field, for the last change only.
7. **A refused save keeps the text.** A failed search says so in the list, with Try again.
8. **The foods search** says which other name matched and whether the text is a whole name. Among equals a food's own name comes before its other names. When no name holds the text, the line matcher is asked, so "organic spinach" finds Spinach.

## Why

1. Adding is done many times in a row, so the field stays put and keeps focus.
2. A food that is held is the answer to "do we have it?" and to "we bought more". Hiding it answers neither.
3. iOS shows the keyboard only for the element the finger tapped. Restyling that element keeps the keyboard; opening another field would not.
4. An add is one tap, so taking it back should be one tap too.

## Costs accepted

1. The full screen is our own, not a dialog: it does not trap focus, and the page behind is only kept from scrolling.
2. The results can cover the top of the pantry.
3. A toast's Undo fades with the toast.
4. Undo does not check what happened since. Undoing an add removes the food even if someone changed it meanwhile.

## Not chosen

1. **A sheet or dialog on a phone.** It needs a second input, and iOS would not show the keyboard for it without another tap.
2. **Asking "are you sure?" before adding.** It slows every add to guard against a rare one.
3. **Hiding held foods**, as before.
4. **Adding the first result on Enter.** "chees" would add whatever sorts first.

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): point 4 also lists own items and ends with the typed words; point 5 starts from the typed words when nothing is exact.

Added later: see [0171](0171-side-panel-undo-on-a-toast-and-drawn-covers.md): point 6's Undo is the app's one Undo, which a removal from the pantry takes over too.

Added later: see [ADR 0178](0178-the-pantry-with-use-first-and-a-panel.md): the add box is in the header, "Add to" shows at the top of what floats under it, and a phone opens it with a + button.
