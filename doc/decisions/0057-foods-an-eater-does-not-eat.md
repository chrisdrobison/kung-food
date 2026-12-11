# 0057: Foods an eater does not eat

Date: 2026-12-11. Status: accepted.

## Context

Issue 219. The planner's first hard constraint is what a person will not or must not eat ([plan 05](../plans/05-ai-mcp-and-planning.md), Filter). This slice lets a member keep, for each eater, a list of catalogue foods that eater does not eat, marked as an allergy or as avoided; names the conflicts on a recipe's page; and makes Suggest meals ([ADR 0055](0055-suggest-meals-by-code.md)) leave out any recipe with such a food. It is code only, with no model. It is not a safety system: it checks the ingredient lines the catalogue recognises and nothing else, and every place that shows it says so. Out of scope: diet labels and food groups, "may contain" and traces, warnings on the shopping list and cook mode (the week plan's are built: [ADR 0059](0059-food-warnings-on-the-week-plan.md)), who eats each night, a model reading unmatched lines, exclusions applying only to the eaters of a meal.

## Decision

1. **The identity is the catalogue food's id.** `EaterFoodExclusion` is `(FoodId, Kind)` with `Kind` `Allergy` or `Avoids`. `Food.Id` is a stable slug of the seed (`peanut`, `green-onion`), so it survives a rename of the food's display name. At most 50 foods per eater (`EaterFoodRules.MaxPerEater`), each food once. The pure `EaterFoodRules.FaultIn` checks them in the order too many, repeated, unknown to the catalogue.
2. **The catalogue is flat, and the cost is stated.** Foods have no parent or "is a" relation, so `peanut` does not cover `peanut-butter`, `peanut-oil` or `satay sauce` (each is its own food or is not in the catalogue). An eater allergic to peanuts needs each such food added. The editing page says "Each food covers only itself: peanut does not cover peanut butter." beside the limits text. A hierarchy would be a catalogue change and a decision of its own.
3. **Stored as rows.** Table `EaterFoodExclusions` with primary key `(HouseholdId, EaterId, FoodId)`, `Kind` text of at most 10 characters, a cascading foreign key to `Eaters`, so removing an eater takes their list with them. The migration is `AddEaterFoodExclusions`. Its Up turns on forced row-level security with the `household_isolation` policy like every household table, and its Down drops the policy. A member gets an `Eaters` row on their first exclusion (until then a member is only a member), and the eater id is the account id as before. There is no foreign key to the catalogue, so a food the seed later drops stays on the list, matches nothing, and is shown by its id.
4. **One command, one list.** `PUT /api/households/{h}/eaters/{eaterId}/foods` takes `{"foods":[{"food":"peanut","kind":"Allergy"}]}` and replaces the eater's whole list; it answers the `EaterSummary`, which also carries `foods` (`food`, `name`, `kind`) on every eater read. It uses the permission that editing an eater uses. A kind that is missing or not one of the two is refused by the request reader as a malformed body (a framework 400), not a Kung Food problem. Problem `eater-foods-invalid` (400) has `reason` `too-many`, `food-repeated` or `unknown-food`, and `food` for the last two. An unknown eater is `no-such-eater`.
5. **Searching the catalogue.** The web app had no catalogue search, so there is one read endpoint, `GET /api/households/{h}/foods?q=`, answered by `SearchFoods` and `FoodCatalogue.Search`: any name of a food, ranked exact, starts with, word starts with, contains, then by name; at most 20 (`SearchLimit`); a blank `q` gives none. It reads the checked-in seed in memory and is household-authorized.
6. **One pure conflicts function.** `FoodConflicts.For(matchedLines, eaters)` gives `RecipeFoodConflict` (eater id and name, food id and name, kind, the ids of the lines that matched), sorted allergies first, then food name, then eater name; `Any` is the cheaper yes or no. The recipe read and the proposer both call it. The matcher is the one that reads a recipe's lines for search and shopping (`FoodCatalogue.Match`, matcher version 1). Nothing is stored on the recipe.
7. **The recipe read.** `GetRecipe` reads the household's eaters once and adds `foodConflicts` and `householdAvoidsFoods` (true when any eater has any food, so the limits text can show even when this recipe is clear). Both are absent from a copy kept before this change.
8. **Suggest meals leaves recipes out.** `ProposeWeek` reads the roster; if nobody has an exclusion it does nothing more. Otherwise it reads every ingredient line of the household's recipes in one query (`IRecipeRepository.ListIngredientLinesAsync`, a join of two tables ordered by recipe) and matches them in memory with the same matcher, so there is no read per recipe and no full recipe read. `WeekProposer` drops a recipe with a conflict for any current eater, whoever eats on a given night. `WeekProposal.LeftOut` counts the recipes dropped for this reason that were otherwise eligible (not planned that week and not in `without`), so the sentence is not inflated by recipes that were out anyway.
9. **Wording and look.** The notice on a recipe says "Contains peanut: Sam is allergic." or "Contains mushroom: Robin does not eat it.", grouping eaters ("Sam and Robin are allergic", "Ada, Robin and Sam do not eat it"), allergies first. An allergy is an alert with the warning-triangle icon; an avoided food is a quieter status notice with another icon, so the difference is not colour alone. The sheet says "3 recipes were left out because someone does not eat an ingredient." (singular for one). The limits text, "Kung Food checks only the ingredient lines it recognises, so the absence of a warning is not a promise that a recipe is safe.", is shown once on the eater editing section and once on a recipe page when the household has any such food. Cook mode is unchanged.
10. **Where it is edited.** The web app had no screen listing eaters, so the section "Foods someone does not eat" is on `/account` (members, and any eater the household has). Each change sends the whole list; the search is debounced; it is off without a connection and says so. Fifty foods stops the search and says why.
11. **The archive.** The household zip does not hold eaters (its readme says "Not included: ... eaters"), so it holds no exclusions either. Nothing changes there.

## Costs accepted

1. A flat catalogue: a food is covered only by its own entry (decision 2).
2. A line the catalogue does not recognise is never checked, and "peanut" written as "groundnuts" is found only if the catalogue knows it as another name of peanut. This is the whole reason for the limits text.
3. Another household's eaters and lists are never visible or matched: every read is scoped and the table has row-level security.
4. A recipe kept for offline reading shows the warnings as they were when it was saved; a change to an eater's list shows after the recipe is read again online.
5. Suggest meals reads and matches every ingredient line of the household's recipes when anyone has an exclusion. A few thousand lines is a single query and a few milliseconds of parsing; it grows with the library.
6. A food dropped from the seed leaves a dangling id that matches nothing (decision 3).
7. The exclusions apply to every current eater, not only those eating a given meal, so one person's allergy removes a recipe from everyone's suggestions.
8. Replacing the list on each change means two members editing one eater at once can overwrite each other; the last write wins.

## Left for later

Diet labels and food groups (vegetarian, nut free, halal), "may contain" and traces, warnings on the shopping list and cook mode (the week plan's are built: [ADR 0059](0059-food-warnings-on-the-week-plan.md)), who eats each night, a model reading lines the catalogue did not match (it would be a proposal the member approves), exclusions applying only to the eaters of a meal, a catalogue hierarchy, listing and adding eaters with no login in the web app, and putting eaters and their lists in the archive.

## Not chosen

1. **Excluding by food name.** Names change and collide; the id is stable.
2. **Storing matches or conflicts on the recipe.** They would go stale whenever the catalogue or an eater's list changed; the matcher already runs on every read.
3. **A conflicts query per recipe in the proposer.** One query for all lines does the same work without a read per recipe.
4. **A warning that says a recipe is safe.** Absence of a warning is not evidence, so no wording or icon says so.
