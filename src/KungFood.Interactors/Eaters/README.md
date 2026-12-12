# Eaters

The people who eat in a household, with or without a login, and the foods each does not eat. Decisions: [ADR 0057](../../../doc/decisions/0057-foods-an-eater-does-not-eat.md), [ADR 0058](../../../doc/decisions/0058-eaters-in-the-web-app.md).

## Rules

1. `Eater.FoodExclusions` is a list of `EaterFoodExclusion` (a catalogue food id and a `FoodExclusionKind`), checked by `EaterFoodRules` and saved by `SetEaterFoods` into `EaterFoodExclusions` (household id, forced row-level security, cascade from `Eaters`).
2. `FoodConflicts` (Domain, pure) turns a recipe's matched lines and the eaters into `RecipeFoodConflict`s. Recipes (`GetRecipe`) and Planning call it; neither stores the result.
3. Only lines the catalogue matched are checked. Anything that shows a conflict says so.
4. The cook log and the week plan keep eater ids with no foreign key.

## Where things are

`EaterHandlers`, `EatersController`. Web app: `features/household/`. `useEaters.ts` is the one list of eaters on `/account`, created by `AccountPage` and given to `EatersSection.vue` (add, rename, remove, online only) and `EaterFoods.vue`, so both show the same people. `eatersSource.ts` calls `AddEater`, `UpdateEater` (sending the eater's dietary flags back unchanged) and `RemoveEater`; `eaterNames.ts` holds the name limit and its two refusals. `features/recipe/RecipeFoodConflicts.vue` is the notice on a recipe.
