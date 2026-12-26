# 0019: Step ingredient links are spans beside plain text

Date: 2026-12-08. Status: accepted.

## Context

Typing `@` in a step links an ingredient line of the same recipe, so the view can mark it and cook mode can later show its scaled amount. The step text must stay plain text a person can read, search and export, and a link must survive reordering, moving and deleting lines.

## Decision

1. A step holds its text and a list of links. A link is `(LineId, Start, Length)`, a span over the plain text counted in UTF-16 code units, ordered by `Start`, inside the text, at least one long and not overlapping another. The domain checks this and the line's membership of the recipe (invariant 4) and reports `RecipeInvalid` with a field path.
2. A write names a link's line by exactly one of `lineId` or `lineRef`. A new line has no id until the server issues one, so it carries a `ref` that is unique within the request and a link may name it. The server refuses an unknown line, an unknown ref, both or neither, and a bad span; it never drops a link silently.
3. Links are stored in `StepIngredientLinks` with composite foreign keys that cascade from the step and from the line. Deleting a line leaves the step text and drops the link. Version snapshots carry the links; older snapshots read as no links.
4. The editor keeps spans right while the text changes by comparing the old and new text (common prefix and suffix), and drops a link when its span is edited into.

## Alternatives considered

1. **Tokens inside the text** (`{{line:...}}`). The text is no longer plain: search, export, diffs and the other readers all have to strip tokens, and deleting a line leaves debris to clean.
2. **Ids made by the client.** Lines would need client-chosen ids, which the server already refuses to trust; a request-local ref gives the same reach without that.
3. **Position-only references** (line number). A link breaks when lines move or a group is removed.

## Costs accepted

1. Spans must be kept right on every text edit, in the editor and in the diff, which compares only the linked lines when the text changed.
2. Create now takes steps as objects, `{ text, links }`, not strings.

Added later: see [0196](0196-ingredients-named-in-a-step-are-found-when-shown.md). The app also finds mentions when it shows a recipe.
