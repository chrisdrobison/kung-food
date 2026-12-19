# 0131: Fixed and to-taste scale modes, set by what a line is for

Date: 2026-12-19. Status: accepted.

## Context

Issue 446, the second slice of scale modes in epic 26, on top of [ADR 0129](0129-scale-modes-discrete-and-sublinear.md) (the modes, the golden fixtures and the pages that show them) and [the measurement and scaling plan](../plans/04-measurement-and-scaling.md). Butter "for greasing" the pan is the same at any batch size, and parsley "for garnish" is whatever the cook wants. No food is either on its own: the line says so.

## Decision

1. **Two more modes.** `ScaleMode` in `KungFood.Kitchen` (and the TypeScript `ScaleMode`) gains `Fixed` and `ToTaste`. No catalogue food uses them, so the seed and the `Foods` column are as they were; `KnownFoodScaleMode` gains `fixed` and `toTaste` so mapping a food is total.
2. **A line's mode comes from its note, over its food's.** `LineScaleMode.For(foodMode, note)`, ported as `lineScaleMode`, reads the note in lower case and matches phrases as whole words. Fixed: `for greasing`, `to grease`, `for the pan`, `for the tin`, `for the dish`, `for frying`, `for deep frying`, `for deep-frying`, `for shallow frying`, `for shallow-frying`, `for dusting`, `for the work surface`, `for rolling out`. ToTaste: `for serving`, `to serve`, `for garnish`, `to garnish`, `for garnishing`, `for sprinkling`, `for finishing`, `to finish`. The word `more` or `extra` in the note ("plus more for serving") means the written amount belongs to the recipe, so neither list applies and the line keeps its food's mode. When both lists match, Fixed wins; with no match or no note the line keeps its food's mode. Nothing is stored; the mode is worked out when a line is shown, and `ScaleModeDisplay` and `WeightViewDisplay` take the line's mode where they took the food's.
3. **Factor exactly 1 changes nothing,** as in ADR 0129.
4. **Fixed.** The amount is not scaled: it is shown as at factor 1 in the current view, and in the weight view as the weight of the written amount. `ScaleModeDisplay.NotScaled` is true when the mode is Fixed, the factor is not 1, the line is not to taste and its amount is above zero. A fixed line is never a discrete range, because the line's mode replaces the food's.
5. **ToTaste.** When the factor is not 1 the amount reads `to taste` in every view, the weight view included, with no `taste and adjust` and no `not scaled`.
6. **Fixtures first, one home.** `scale-modes.json` gains the fixed and to-taste rows and an `expect.notScaled` (absent means false); `line-modes.json`, in the same folder, holds the line rule (a note and a food's mode to the line's mode). The C# `ScaleModeDisplayTests` and `LineScaleModeTests` and the TypeScript `scaleModes.test.ts` read them; no other test repeats the rules.
7. **On the pages.** The recipe page and cook mode pick the line's mode from the food's mode and the line's note. `not scaled` is short muted text where `taste and adjust` goes: under the food name in an ingredient list, after the line in the cook ingredient sheet ("2 tbsp butter, not scaled") and inside the parentheses of an amount in a step ("(2 tbsp, not scaled)"). A to-taste amount is the words `to taste` in the amount's place. The shared recipe view uses the same panels and the add-to-shopping dialog the same amount text, so both follow a line's note too.

## Not built

A per-line mode override in the editor and storing a line's mode, a Fixed or ToTaste mode for a catalogue food, scale modes in the shopping list sums, the planner and MCP, pan size by area, the count bridge and the purpose phrases of other languages.
