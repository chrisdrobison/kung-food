# 0092: Curated substitutes: a hand-written table says what in the pantry can stand in for a food to buy

Date: 2026-12-16. Status: accepted.

## Context

Issue 358, the second slice of epic 24, after the pantry fit ([ADR 0090](0090-pantry-fit-on-recipes.md)). A recipe line whose food is to buy is often something the house can replace: buttermilk with milk and lemon. The plan left open where such a table comes from and under what licence ([plan 06](../plans/06-shopping-pantry-collaboration.md)).

## Decision

1. **The table** (`Pantry/substitutes.json` in the Domain, embedded and read by `Substitutes.Curated`) is written by hand for this project, like the food list. A row is a catalogue food, the catalogue foods to use for it and one or two sentences saying how, with the ratio and any caveat; a food has several rows, best first. Ratios are facts and the words are ours: no text or table is copied from a source, so it has no licence to keep.
2. **What a row may bring in.** A row brings in no common allergen (milk, egg, fish, shellfish, tree nut, peanut, wheat, soy, sesame), meat or alcohol that the replaced food does not have, and no nut replaces another nut. Review keeps this; no check does. Every food is in the food list, no row uses the food it replaces, and no two rows are alike (`TheSubstitutes` checks these and that each sentence ends in a full stop and has at most 90 characters).
3. **When a row is usable** (`Substitutes.For`): every food of it is in the catalogue and its line fit is on hand or staple (`PantryRules.LineFitOf`), and at least one is on hand. The first usable row in the table is the one given. Substitutes do not chain.
4. **The fit.** Only a to-buy line can become `LineFit.Substitute`; on hand, staple and unrecognised lines are as before. Its food leaves `Missing` and is named in `Substituted`, once each in recipe order, and the line carries the sentences as `Substitute`. Amounts and use-by dates are not looked at.
5. **Eaters.** Both fit handlers read the household's eaters and leave out every row that uses a food any eater has as an allergy or to avoid (`Substitutes.Without`). The next row is tried; with none left the line is to buy.
6. **The planner does not change.** `PantryFit` still counts the food as to buy.
7. **On screen.** The words are what to buy ("Nothing to buy" only when nothing is missing and nothing is unrecognised), then "1 substitute" or "2 substitutes", then "1 to check". "What can I make" orders by fewest things to buy, then fewest substitutes, then the list's order, and the status says how many of the recipes that need nothing use a substitute. The recipe page marks the line "Substitute" and shows the sentences under its name. Add to shopping list starts a substitute line not ticked.

## Why

A table in the Domain is read by a pure function, so the rule is tested without a host and ships with the food list. Keeping what a row may bring in to review is cheaper than a check that would need every food's allergens, which the catalogue does not hold.

## Costs accepted

1. The eater check goes by catalogue food: someone who lists only milk is still offered butter.
2. Amounts are ignored, also when the recipe already uses the substitute's food elsewhere.
3. The ratios are US measures and are not worked out for the recipe's amount.
4. The ratios are general kitchen knowledge, not tested by cooking.
5. The planner and the recipe page now differ on a food with a substitute.

## Not built

Similar foods by embedding, a model's suggestion, the amount worked out for the recipe's own amount or scale, metric ratios, substitutes in the planner, cook mode, MCP or the shopping list, a household's own substitutes, and sorting by "expiring soon".

## Not chosen

1. **Storing the table in Postgres.** Nothing edits it at run time, and a file checked in is reviewed with the code that reads it.
2. **Structured ratios.** Without amounts worked out, a number a program could use would never be used; the sentence is what people read.
