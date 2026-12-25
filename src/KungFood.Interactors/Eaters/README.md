# Eaters

The people who eat in a household, with or without a login, and the foods each does not eat. Decisions: [ADR 0057](../../../doc/decisions/0057-foods-an-eater-does-not-eat.md), [ADR 0058](../../../doc/decisions/0058-eaters-in-the-web-app.md).

## Rules

1. `Eater.FoodExclusions` is a list of `EaterFoodExclusion` (a catalogue food id and a `FoodExclusionKind`), checked by `EaterFoodRules` and saved by `SetEaterFoods` into `EaterFoodExclusions` (household id, cascade from `Eaters`).
2. `FoodConflicts` (Domain, pure) turns a recipe's matched lines and the eaters into `RecipeFoodConflict`s. Recipes (`GetRecipe`) and Planning call it; neither stores the result. Both give it the foods of linked recipes too, on the line that links to them, from `LinkedFoods` ([ADR 0166](../../../doc/decisions/0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md)); a new check of what someone may eat takes its foods from there. A shared cookbook's recipe is checked by its own lines only.
3. Only lines the catalogue matched are checked. Anything that shows a conflict says so.
4. The cook log and the week plan keep eater ids with no foreign key.

## Where things are

`EatersHandlers`, `EatersController`. Web app: `features/household/`. `useEaters.ts` is the one list of eaters on `/account`, created by `AccountPage` and given to `PeopleSection.vue` (the list), `AddPersonPanel.vue` and `PersonPanel.vue` (name, `PersonFoods.vue` and remove, online only), so all show the same people. `usePersonChanges.ts` sends the changes to one person one after another. `eatersSource.ts` calls `AddEater`, `UpdateEater` (sending the eater's dietary flags back unchanged) and `RemoveEater`; `eaterNames.ts` holds the name limit and its two refusals. `features/recipe/RecipeFoodConflicts.vue` is the notice on a recipe.
