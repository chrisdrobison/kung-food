# 0128: Take, crop and rotate a photo in the browser before it is sent

Date: 2026-12-18. Status: accepted.

## Context

Issue 439. A member photographs a recipe card or a dish with the phone and wants to cut away the table and turn the photo upright before it is held for the recipe ([ADR 0036](0036-photo-saved-with-the-recipe.md)) or read by a vision model at import ([ADR 0031](0031-reading-scans-and-photos-with-a-model.md)). The server already decodes, orients and resizes every photo ([ADR 0002](0002-managed-image-processing.md), [ADR 0033](0033-recipe-photos.md)); what it cannot know is which part the member wants. [The architecture plan](../plans/01-architecture.md) lists camera capture and crop as a gap to build ourselves.

## Decision

1. **The crop is made in the browser, on a canvas, and replaces the file.** The browser decodes the photo with the EXIF orientation applied, so the member sees it upright, and the result is an ordinary JPEG (quality 0.9, longer side at most 4000 px, scaled down and never up, named after the original with `.jpg`) sent through the existing endpoints. The server, the API and the OpenAPI file do not change.
2. **Our own component, no library.** A frame with four focusable corner handles (44 px hit area; arrow keys move one by 1% of the photo's side, Shift by 10%), a movable frame, quarter turns and Reset. The frame stays inside the photo and is at least a tenth of each side. The maths is a pure module (`features/photo-edit/crop.ts`) that Vitest drives; the canvas is exercised once, in a real browser, by an acceptance journey.
3. **Metadata is dropped.** Re-encoding writes none of the original's EXIF, so the GPS position of a photo is not sent. A photo that is not cropped is sent as it was, with its metadata, as before: the server keeps that original as sent, and only its sized copies carry no metadata.
4. **Only a photo the browser can show is offered the crop.** A HEIC file in a browser that cannot decode it gets no button and is sent as it is; the server decodes it. If the browser cannot open a photo once the sheet is open, the sheet says so and offers only Cancel.
5. **Take a photo is shown only where the main pointer is coarse.** It is a file input with `capture="environment"`, which opens the phone's own camera app. On a computer it would only be a second file chooser. The photo taken is held, or chosen, exactly like a chosen file, with the same 15 MB check.
6. **It works offline.** Nothing is sent until Save in the editor or Import file on the import page.
7. **Where.** The editor's held photo and the import page's "File" source for an image file, which gains a preview of at most 12 rem. A photo already saved on a recipe is not cropped (the original is not on the device).

## Costs accepted

1. A crop cannot be undone after Use photo: the original is not kept. Choosing the photo again gets it back.
2. Every crop is a second JPEG compression, at 0.9. A photo that is only turned is also re-encoded.
3. A browser that applies no EXIF orientation when it decodes would show a rotated photo sideways; current Chrome, Safari and Firefox apply it.
4. The camera is the phone's own app, so there is no live view in the page and a desktop with a webcam has no Take a photo.
5. Only the canvas in Chromium is tested here; a real iPhone has not been tried.

## Not chosen

1. **Sending a crop rectangle to the server.** It changes the API and needs the original kept for every photo, to be applied again when the photo is made.
2. **A library such as cropperjs.** A dependency for four handles and a rectangle, with styling of its own that would need to follow ours ([ADR 0084](0084-control-sizes-follow-the-pointer.md)).
3. **A live camera view in the page (`getUserMedia`).** A permission prompt and a camera screen to build, when the phone's camera app is better at taking the picture.
