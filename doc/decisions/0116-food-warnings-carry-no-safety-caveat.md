# 0116: Food warnings carry no safety caveat

Date: 2026-12-18. Status: accepted.

## Context

[ADR 0057](0057-foods-an-eater-does-not-eat.md) and [ADR 0059](0059-food-warnings-on-the-week-plan.md) showed a limits sentence, "No warning is not a promise of safety: only recognised ingredient lines are checked.", on the recipe page, the eaters' editor and `/plan`, and the MCP tools repeated it. Kung Food is a recipe app, not a food-safety system, and the people who use it know a recipe app does not vouch for what they eat. The sentence was noise on every page that showed it.

## Decision

1. **No caveat anywhere.** The web app, the HTTP API's descriptions and the MCP tools no longer say what a food warning cannot promise. The warnings themselves, the allergy refusal and Suggest meals leaving recipes out are unchanged.
2. **`householdAvoidsFoods` is gone** from the recipe read, the week read and `get_week_plan`, because it existed only to show the caveat.
3. **The MCP `limits` field is gone** from `validate_plan` and `propose_week_plan`.
4. **The eaters' info popover** no longer says that a food covers only itself.

## Costs accepted

1. A person who expects the catalogue to know every ingredient is not told otherwise.
