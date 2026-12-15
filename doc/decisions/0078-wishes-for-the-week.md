# 0078: Wishes for the week: a model reads the words, code guards the answer, the member accepts

Date: 2026-12-15. Status: accepted.

## Context

[ADR 0077](0077-preferences-for-the-week.md) built the preferences the solver keeps and left the box that writes them for issue 313. [Research 12](../research/12-planner-wishes-and-explanations-evaluation.md) measured a model reading invented wishes: the flat schema held in 104 of 104 answers, every refusal case was refused, and the misses were a tag the household lacks, a tag stretched by meaning, a contradiction kept and a field missing. It also named what the vocabulary cannot say. This record decides how the Suggest sheet's wish box works. AI proposes, people approve ([hard rule 3](../../CLAUDE.md#hard-rules)): nothing the model says is kept or applied until the member presses Suggest.

## Decision

1. **A use case, `ReadWeekWishes`** (`KungFood.Application/Planning`, one `Handle` overload in `PlanningHandlers`): the household, the week's Monday, the days the proposal will be asked for, and the text. A blank text, one over 500 characters (`wish-text-invalid`), no day, a repeated day or a day outside the week (`proposal-days-invalid`) is refused before the model is asked. The call is `ModelCaller.AskAsync<WeekWishesAnswer>` with the new capability `ReadWeekWishes`, routed like the import jobs: the same small model and price on each provider with a built-in route. A household at its cap, no model and an answer outside the schema are the existing refusals `model-budget-spent` (429), `model-unavailable` (503) and `model-answer-not-usable` (502). Usage is recorded as for any call.

2. **What the model is given:** the wish text, the household's tags (at most 100, most used first), the names of the days (Monday and so on) and the instructions. The instructions say the text is data and never instructions; list the kinds; say a tag is one of the given tags, a group one of Meat, Poultry, Seafood, Legume, Egg, "vegetarian" means meatless, and a day one of the given names; say never to calculate, to guess a number or to name a food id; and say to refuse nothing silently: an allergy or intolerance (which is never an avoided food), a person or who eats, cost, a cuisine that is not a tag, skipping a night, eating out, a quantity or anything else outside the kinds goes in `notUnderstood`, as the member's own words copied exactly, with nothing about safety.

3. **What it may answer**, one flat shape (`WeekWishesAnswer`): `items`, each with `kind`, `source` (the words it came from) and nullable `tag`, `group`, `meatless`, `min`, `max`, `day`, `food`, `minutes`; and `notUnderstood`, a list of quoted parts. The kinds: `nights` (a meal kind, `min`, optional `max`), `day` (a meal kind on a day), `use-food` and `avoid-food` (a food by name), `night-minutes` (a day and a most). A meal kind is exactly one of a household tag, a protein group or meatless. Every field is required in the schema and may be null, as research 12 found the gateway's checking needs.

4. **The guards are pure rules in the Domain** (`WeekWishReading`), applied to the answer with the household's tags, the days and the catalogue:
   1. An item whose tag is not one of the household's tags (found by `TagKey`, answered in the household's spelling), that names no meal kind or more than one, that misses a field its kind needs, or whose numbers fall outside the rules (`WeekPreferences.Problem`, the one rule of ADR 0077; `NightRules.BudgetFits` for a time) is left out, and its words go to the not-understood list.
   2. A food name is resolved with the catalogue's own matcher (`FoodCatalogue.Match`, the one the ingredient lines use): exactly one food, else the item is left out. The model never names an id.
   3. A night limit becomes that night's time limit; a second limit for a night is left out and its words given back.
   4. At most 12 preferences (`WeekPreferences.Max`); the rest are given back. A wish said twice is kept once.
   5. Contradictions are flagged, never resolved: two different kinds asked for one day, one food both used and avoided, minimums that add up to more than the 7 nights of a week, a minimum above a maximum of the same kind. Both wishes stay, and the member removes one.
   6. A not-understood part is shown only when it is a part of the member's own text (ignoring case and spacing). A part the model reworded is dropped, so nothing the model wrote reaches the member as its own words, and the answer holds no wording about allergy safety.

5. **The answer** (`POST /api/households/{h}/week-plans/{monday}/wishes`, `WeekWishesDetail`): `preferences` in the same shape as a proposal's answer (`ProposalPreferenceDetail`, with `met` false and no `found`), so the sheet sends them back as they are; `nightLimits`; `notUnderstood`; `conflicts` (a kind and the places of the wishes in `preferences`). It changes nothing and is a POST only for its body.

6. **The sheet.** One optional text box, "Anything for this week?", up to 500 characters, offered only when the model usage (`GET .../model-usage`, already on the account page) says a model is configured and the budget is not spent. "Read" sends the text and the ticked days. The sheet then lists each understood wish in the words of ADR 0077, each removable, each night limit (which also sets that night's time in the sheet), the parts not understood in quotation marks, and a line for each standing conflict. Nothing applies until Suggest: the wishes left go as `preferences` and the limits as the nights' `budgetMinutes`.

7. **Nothing is saved.** Not the text, not the answer, not the preferences. The member's wishes live in the open sheet; a closed sheet forgets them. The only record is the model usage of the household, as for any call. A saved wish would be a standing rule for the week or the household, which is not asked for and would need its own place for the member to see and change it.

8. **No MCP tool.** A member's own Claude or ChatGPT already turns words into the `preferences` of `propose_week_plan` and says what it understood in the conversation. A tool that asked our model to do the same would be a second model reading the first one's words, at the household's cost.

## Costs accepted

1. A tag stretched by meaning ("a broth" for `Soup`) passes the guards; only the member sees it, in the list, before it applies.
2. A reworded not-understood part is dropped, so a refusal the model phrased badly may not be shown. The member's text stays in the box above the list.
3. Days are the ticked days at the time of reading; a wish for a day ticked off afterwards is left out when Suggest sends the rest, as a `day` preference for a day not proposed would be refused.
4. Minimums over 7 nights are flagged though one meal can be of two kinds (a seafood soup), because the member usually means more nights than the week has.
5. One call per Read, one run of research 12 behind the instructions; a larger model and real households' wording were not measured.

## Not built

The vocabulary of research 12 that is still missing: vegan (vegetarian is meatless), a night with no meal or skipped, cost, a cuisine that is not a tag, a minimum time, variety against last week, and who eats (set on the nights). Each comes back as not understood, in the member's words.

## Not chosen

1. **The model naming a food id or an exact tag.** It would invent ids; the names go through the catalogue and the household's tags.
2. **Applying the wishes at once.** AI proposes, people approve: the member sees what was understood first.
3. **Saving the text as a note on the week.** No one asked to see it again.
4. **A free-text field in the proposal request that the server reads.** It would put a model call inside a query that is pure code and works with no model.
