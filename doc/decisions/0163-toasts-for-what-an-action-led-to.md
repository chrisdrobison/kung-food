# 0163: What an action led to is a toast

Date: 2026-12-21. Status: accepted.

## Context

"“Lentil soup” was deleted." stayed at the top of the recipe list until the page was left, and so did the message of every failed save. Two toast wrappers existed and three screens used them.

## Decision

1. **What an action led to is a toast**, whether it worked or not, in a dialog too. It fades by itself: after 5 seconds when it worked, 8 when it did not. It can be closed sooner, and pointing at it holds it.
2. **`useErrorToast(problem)` watches the message** a composable already holds. The same words set again are a new toast, and clearing the message takes the toast away.
3. **What describes the page stays on the page** as an `AppAlert`: something that could not be loaded, with its Try again; an allergy or other warning; an instruction such as "Check your email"; a report such as an archive's summary; a conflict that offers a choice.
4. **A field's error stays at its field**, which takes focus. A failure that belongs to no field no longer moves focus: the toast is read out at once.
5. **On a phone a toast sits above the tab bar.**

## Costs accepted

1. A failure that was missed cannot be read again. What was typed is still there, so the action can be repeated.
2. A failure told in cook mode wears the app's theme, not the night one, because toasts are drawn on the page body.

Added later: see [0165](0165-pantry-add-box.md): a toast can carry an Undo, and the pantry's full-screen add box on a phone says it on a line instead.

Added later: see [0171](0171-side-panel-undo-on-a-toast-and-drawn-covers.md): a toast's Undo is one for the whole app and goes with the household or the sign-in, and on a desktop toasts stand left of an open panel.
