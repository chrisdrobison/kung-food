# 0018: SortableJS for dragging in the recipe editor

Date: 2026-12-08. Status: accepted.

## Context

Lines drag between groups and groups drag as containers, by mouse and by touch. HTML5 drag and drop alone does not work on iOS touch screens. Keyboard and screen reader users need another way regardless.

## Decision

1. Pointer dragging uses SortableJS (MIT) with `forceFallback`, so mouse and touch take one code path. It is imported only in `src/web/src/ui/` (`AppSortable.vue`); a lint rule rejects it elsewhere ([hard rule 9](../../CLAUDE.md#hard-rules)).
2. SortableJS moves DOM nodes itself, which Vue does not expect. On drop the wrapper puts the node back where Vue rendered it and emits the move; the draft model applies it and Vue re-renders.
3. Only a visible handle starts a drag (`touch-action: none` on it), so text fields stay selectable and the page scrolls by touch elsewhere.
4. Keyboard moves do not use the library: Alt+ArrowUp and Alt+ArrowDown call the same model operations and are announced in an `aria-live="polite"` region.

## Costs accepted

1. A dependency that is not Vue-aware, with the DOM restore above.
2. The drop position comes from the library's index, so the model clamps it and keeps each group's trailing blank row last.
