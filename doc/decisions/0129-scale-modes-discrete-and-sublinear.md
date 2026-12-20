# 0129: Scale modes: seasoning says taste and adjust, eggs scale to whole numbers

Date: 2026-12-18. Status: accepted.

## Context

Issue 441, the first slice of scale modes in epic 26, on top of [the measurement and scaling plan](../plans/04-measurement-and-scaling.md) (behaviour 6, the "3 eggs ×½" row), [ADR 0044](0044-food-catalogue.md) (the catalogue and its seed), [ADR 0047](0047-weight-view.md) (the browser scales with the Kitchen port) and [ADR 0106](0106-scale-from-an-ingredient.md) (a Kitchen rule gets golden fixtures that C# and TypeScript both pass). Linear scaling gives `1½ eggs` for 3 eggs at ×½ and a doubled teaspoon of salt with no warning that it is probably too much.

## Decision

1. **A food has a scale mode.** `ScaleMode` (`Linear`, `Discrete`, `Sublinear`) is in `KungFood.Kitchen`. `foods.json` gives an optional `scaleMode` per food; absent means Linear. Sublinear is every food in the category `Spice` and `hot-sauce`. Discrete is `egg`, `egg-white`, `egg-yolk`, `bay-leaf` and the whole spices counted in pieces (`cinnamon-stick`, `whole-cloves`, `cardamom`, `star-anise`); Discrete wins over the Spice rule. No food was added.
2. **Stored and sent as the catalogue is.** The migrator loads the mode into a `ScaleMode` column on `Foods` (the enum's name, as category and aisle are stored; existing rows start at Linear); the seed hash includes it, so a changed mode reloads and reindexes. `IFoodCatalogue` carries it on `Food`. `KnownFoodDetail` sends it as `scaleMode`: `linear`, `discrete` or `sublinear`.
3. **Factor exactly 1 changes nothing.** Neither mode applies.
4. **Sublinear.** The amount scales linearly and is shown in full, as Linear shows it. `ScaleModeDisplay.TasteAndAdjust` is true when the mode is Sublinear, the factor is above 1 and the line has an amount above zero; never for a to-taste line, a zero amount or a factor at or below 1, and it does not depend on the units view. The page shows the words `taste and adjust` after the amount. Nothing is reduced silently.
5. **Discrete.** Only for a count (no unit) and only when the factor is not 1. For a scaled amount that is not whole, low is the amount rounded down but at least 1 and high is the amount rounded up; when they are equal one number shows (`1 egg` for 1 egg at ×⅓). A range line takes low from its low end and high from its high end; ends that both come out whole stay the ordinary range. An approximate count that shows as a range loses its "about", because the range already says it is not exact; a whole result keeps it. The noun follows the high end, so `1 to 2 eggs`. A line with a unit scales as today. A Linear count still rounds to halves.
6. **Weight view.** A line with a weight estimate shows the grams or ounces as before; a count line that falls back to a count follows the Discrete rule. The flag is the same in every view.
7. **Fixtures first, one home.** `src/fixtures/kitchen/scale-modes/scale-modes.json` holds the rows (expected values worked out by hand); the C# `ScaleModeDisplayTests` and the TypeScript `scaleModes.test.ts` both read them, and no other test repeats the rules. The seed's modes are tested once in the specs, the column once in the integration tier, the wire name once in the web host tests.
8. **On the pages.** The recipe page and cook mode (the ingredient sheet, a step's linked ingredients and the amounts inside a step) show the amount through the TypeScript port. `taste and adjust` is short muted text: under the food name in an ingredient list, after the line in the cook ingredient sheet ("1½ tsp salt, taste and adjust") and inside the parentheses of an amount in a step ("(1½ tsp, taste and adjust)"). A recipe kept offline before this change has no `scaleMode` and reads as Linear. The add-to-shopping dialog uses the same amount text, so it shows a discrete range too, and no flag.

## Not built

Fixed and ToTaste modes, a per-line override in the editor, the "or weigh ~75 g" hint beside a discrete range, a curve that reduces sublinear amounts, scale modes in the shopping list sums, the planner, MCP and the shared recipe view, pan size, the count bridge and correcting a weight per household.

Added later: see [ADR 0131](0131-fixed-and-to-taste-scale-modes.md) for Fixed and ToTaste.

Added later: the file moved to `src/KungFood.Domain/Data/`, see [0153](0153-reference-data-in-one-folder.md).
