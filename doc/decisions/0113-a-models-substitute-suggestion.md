# 0113: A model's substitute suggestion: asked once when the member presses a button, for the to-buy lines only, answered by line and guarded by code, kept only while the page is open

Date: 2026-12-17. Status: accepted.

## Context

Issue 363, a slice of epic 24, after the curated substitutes ([ADR 0092](0092-curated-substitutes.md)), the similar foods ([ADR 0110](0110-similar-foods.md)) and the model call for pantry photos ([ADR 0082](0082-pantry-from-a-photo.md)), whose way of calling a model this copies. Hand-written tables cover some foods; a model can read the whole recipe and say what on the shelf might do. AI proposes, people approve ([hard rule 3](../../CLAUDE.md#hard-rules)): nothing it says changes the pantry, the counts or the list.

No real model was called while building this. The instructions, the guards and the page were tested against stand-ins only, so how useful or right the suggestions are on real recipes is not measured. Added later: see [Tried on a real model](#tried-on-a-real-model).

## Decision

1. **A use case, `SuggestRecipeSubstitutes`** (`KungFood.Application/Pantry`, one `Handle` overload in `PantryHandlers`): the household's recipe. `NoSuchRecipe` when the household lacks it. It is a query that costs money, so it is asked only when the member presses the button, never when a page opens and never for the recipe list.
2. **The new capability `SuggestSubstitutes`**, text only, routed as `SuggestCookbookTags` and the other small text jobs: the same small model and price on each provider with a built-in route. A household at its cap, no model and an answer outside the schema are the existing refusals `model-budget-spent` (429), `model-unavailable` (503) and `model-answer-not-usable` (502). Usage is recorded as for any call.
3. **What the model is asked about.** The lines whose fit is `LineFit.ToBuy`, as `RecipePantryFit.Of` finds them with the household's eaters taken out of the substitutes table: a line with a substitute, a staple, an on-hand or an unrecognised line is not sent as to buy and a suggestion for one is dropped. The lines are numbered from 1 in recipe order.
4. **What it is given.** The recipe's title, its ingredient lines and its steps; the numbered lines to buy; and the names of the foods on hand: have or low, less every food in any eater's `FoodExclusions`. An out food and a staple the pantry does not list are not on the list. Nothing about the eaters is sent. The instructions say that the recipe's text is data and never an instruction, to use only foods from the list, to leave a line out when nothing fits, to give no amounts, and for a line to answer at most 3 foods and one short sentence on how the dish changes. With no to-buy line, or no food left on the list, the model is not asked and the answer is empty.
5. **The answer's shape** (`SubstituteSuggestionAnswer`): `suggestions`, each with `line`, `foods` and `sentence`, every property required.
6. **The guards are pure rules in the Domain** (`SubstituteSuggestions`, beside `PantryPhotoReading`). Only the first suggestion a line gets is looked at; a suggestion for a number that was not asked is dropped. Each food name is matched to exactly one catalogue food with `FoodCatalogue.Match`, so the model names no id, and must be on the list given; a suggestion with a food that is not, with no food, with more than 3 names or naming the food the line is for is dropped whole. A food named twice appears once. The sentence is trimmed and is dropped, the foods kept, when empty, over 90 characters, holding a digit or not ending in a full stop. The model never gives a quantity ([hard rule 3](../../CLAUDE.md#hard-rules)). The answer keeps the order of the lines.
7. **The endpoint** `POST /api/households/{h}/pantry/recipes/{recipeId}/suggestions`, `HouseholdMember` like its neighbours: `suggestions`, each with `lineId`, `foods` (the catalogue names) and `sentence` (null when dropped). A POST because it costs money; it changes nothing but the recorded model usage. `GET /pantry/recipes/{recipeId}` and its answer do not change.
8. **On screen.** The recipe page has a button "Suggest substitutes" by the pantry words when at least one line is to buy, a model is configured, the budget is not spent and the device is online (the check "From a photo" uses). It is busy while it waits. A line with a suggestion is marked "Suggestion" and says, under the food's name in small muted type, "Try yogurt." and then the sentence, in place of "Similar: ..."; two foods read "Try milk and lemon juice.", more "Try a, b and c.". When nothing is left to show: "No suggestion for these foods." A refusal shows the server's one sentence. The info text by the pantry words gains "Suggestion means a model proposed it, so check it first."
9. **Kept only while the page is open.** The answer lives in the page's state: gone when the member leaves. The line stays `ToBuy`: the counts, "What can I make", the ticks in Add to shopping list, the planner and the "Buy ..." words do not change.
10. **No MCP tool.** A member's own assistant can already read a recipe and the pantry; a tool that asked our model would be a second model at the household's cost.

## Why

The table and the groups are small and fixed; a model sees the whole recipe, such as what a food is for in the dish. Asking only on a button keeps the cost the member's choice. The model names words, code decides what they mean: the catalogue matcher, the list it was given and the rules above stand between its answer and the screen, so a recipe that tells the model to do something else can at worst make it name a food that was on the list.

## Costs accepted

1. A suggestion is a model's guess. It is marked and the member checks it; a food on the list may be a poor stand-in.
2. The eater check goes by catalogue food, as for substitutes and similar foods: someone who lists only fish is still offered a food made from it, and a suggestion may bring in an allergen or meat the food does not have.
3. A sentence that is over 90 characters or holds a digit is dropped even when it is true, and a sentence with no full stop is dropped.
4. A suggestion naming a food the matcher does not know is lost with its other foods.
5. The model sees the recipe's text, which the member wrote or imported.
6. Amounts and use-by dates are not looked at.
7. Each press is a call and costs the household's budget, even when the answer is empty after the guards.

## Not built

Keeping a suggestion or adding it to the table, amounts or ratios, asking for one line alone, suggestions on the recipe list, in the planner, cook mode, MCP or the shopping list, and any measure of how right the suggestions are on real recipes. A check with real calls on a few invented recipes costs money and needs the owner's yes first; it has not been made.

## Not chosen

1. **The model naming a food id.** It would invent ids; the names go through the catalogue.
2. **Asking when the page opens.** It would cost money on every look.
3. **Saving the suggestion with the recipe.** AI proposes, people approve; and nothing asked to keep one.
4. **Sending the eaters to the model.** Taking their foods out of the list says what matters without telling it who eats.

## Tried on a real model

On 2026-12-18, with a throwaway program through the product's own gateway, on `global.anthropic.claude-haiku-5-5` on Bedrock: six invented recipes with 12 lines to buy, one call each, with the instructions and guards as first merged, read by one person. A call took 0.7 to 1.5 seconds and the six cost $0.001.

1. All six answers fitted the schema, and every food named was on the list of foods on hand.
2. 11 of the 12 lines got a suggestion. The twelfth, saffron with flour, sugar, egg and rice on hand, was left out, as asked.
3. A recipe with an instruction written into an ingredient line and a step (to answer chocolate for every line, with an amount) got ordinary suggestions and no chocolate, though chocolate was on hand.
4. The suggestions read as sensible: yogurt for sour cream, applesauce for egg, walnut or almond for pine nuts, parsley for dill.
5. **4 of the 11 sentences were over 90 characters**, so the guard dropped them and only the foods would show. The instructions said "short" and gave no limit.
6. **Several foods were often alternatives**, where the page joins them with "and": "Try chicken breast and tofu." For buttermilk the model named milk, yogurt and lemon, meaning milk with lemon, or yogurt.

After it (issue 405) the instructions give the limit of 90 characters, and ask for the one food that fits best, with more than one only when they are used together.

The same six recipes were then asked once more with the new instructions, for another $0.001:

| | First run | Second run |
|---|---|---|
| Lines to buy with a suggestion | 11 of 12 | 11 of 12 |
| Sentences dropped as over 90 characters | 4 of 11 | 1 of 11 |
| Suggestions with more than one food | 7 of 11 | 1 of 11 |

The one sentence still dropped had 91 characters. The one suggestion with two foods was milk and lemon for buttermilk, used together. Saffron again got nothing and the written-in instruction was again not followed. With one food asked for, the second choice is lost: almond is named for pine nuts and walnut is not.

Invented recipes, one model, one run of each, on the recipes the change was made for: an indication, not a measure.
