# 0036: The editor holds a photo change and sends it with Save, after the recipe

Date: 2026-12-09. Status: accepted.

## Context

Issue 175. [ADR 0033](0033-recipe-photos.md) item 10 had the editor send a photo the moment it was chosen and delete it the moment removal was confirmed, while every other field waited for Save. Leaving without saving kept the photo change, and a recipe that had not been saved yet could have no photo, because there was no recipe to send it to. The API is unchanged by this decision: `PUT` and `DELETE .../photo` stay as ADR 0033 made them.

## Decision

1. **The editor holds the change.** Choosing a file keeps the `File` in the editor (`useHeldPhoto`) and shows a preview from a local object address, revoked when it is replaced, discarded or the editor is left. It is marked in words ("New photo, saved when you save the recipe") and has **Discard new photo**. The 15 MB check still runs when the file is chosen and refuses before anything is held. A file the browser cannot preview, such as HEIC, shows its name in a neutral box.
2. **Removal is marked, not sent.** **Remove photo** marks it for removal with no dialog ("The photo will be removed when you save the recipe") and **Keep the photo** undoes it. Choosing a file while a removal is pending replaces the removal with the file.
3. **An unsaved change like any other.** A held photo or a pending removal counts with the edited fields for the leave-without-saving question and the browser's unload warning. Leaving sends nothing.
4. **Order on Save.** The recipe is saved first (POST for a new recipe, PUT for an existing one); only if that succeeds is the photo sent (`PUT` with the file, or `DELETE`) to the saved recipe's id. If the recipe is refused nothing about the photo is sent and the change stays held. When only the photo changed (the recipe's fields equal what was last saved), no recipe request is made and no version is written.
5. **The recipe can save while the photo fails.** The editor stays, says "The recipe was saved, but the photo was not" with the server's reason, keeps the photo change held and reloads its fields from the saved recipe, so the next Save sends only the photo and a new recipe is not created twice.
6. **A new recipe can have a photo** (add only; there is nothing to remove). The import review editor does not show the area: its photo is the page's, chosen with **Keep this photo** ([ADR 0034](0034-the-photo-of-an-imported-recipe.md)), which is unchanged.
7. **Offline.** The editor lets fields be changed offline and refuses only at Save, so a photo can be held offline in the same way; nothing is sent until a Save that reaches the server.

## What this changes from ADR 0033

One rule for the editor: nothing is stored until Save, photo included. The sentence "A photo is saved as soon as you choose it" and the confirmation dialog on removal go, since nothing is lost before Save.

## Costs accepted

1. The photo is prepared after Save, not while the member is still editing, so the recipe page shows "Preparing the photo" for a moment longer.
2. Two requests make one save. The recipe can save and the photo fail; the member is told, and the photo stays held for another try. The two are not one transaction.
3. A held file lives in the page's memory only. A reload loses it (the unload warning covers it).

## Not chosen

1. **Sending the photo in the recipe request.** It would change the API and the recipe's versions, which ADR 0033 keeps apart from the photo.
2. **Keeping the immediate send and only adding a photo to a new recipe.** The editor would keep two rules.

Added later: see [ADR 0128](0128-crop-and-rotate-in-the-browser.md): the held photo can be taken with the camera and cropped and rotated before Save.

Added later: see [ADR 0184](0184-check-an-import-with-its-photo-and-source.md). The import review editor has the photo area, in place of the checkbox of item 6.
