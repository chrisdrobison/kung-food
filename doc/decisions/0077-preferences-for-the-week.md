# 0077: Preferences for the week: wishes the solver keeps by points, and the answer says which are met

Date: 2026-12-14. Status: accepted.

## Context

[ADR 0076](0076-the-week-solver.md) point 10 says a model will turn free-text wishes into preferences that a member sees and accepts before the solver uses them. Issue 313 builds that box. This record, issue 323, builds the part under it that needs no model: what a preference is, how the solver keeps one, and how the answer reports it. With it an assistant already says "one soup night, seafood on Friday, use the spinach, no mushroom" through `propose_week_plan`, and the Suggest sheet shows what came back.

What a recipe gives the solver for this: its tags (typed labels, one key each through `TagKey`), the protein groups and the catalogue foods of its matched lines (`MealProfile`). Nothing is read that was not already read.

## Decision

1. **A kind of meal** (`MealKind`) is one of: a recipe tag, found by its `TagKey` so "Soup" and "soup" are one; a protein group (`Meat`, `Poultry`, `Seafood`, `Legume`, `Egg`), which a recipe has when its matched lines include a food of that category; or `Meatless`, a recipe whose groups include none of `Meat`, `Poultry`, `Seafood`. A recipe whose lines the catalogue does not recognise has no group, so it is meatless and is not seafood.

2. **A preference** (`WeekPreference`) is one of four kinds, at most 12 to a request:
   1. `Nights`: a kind, a `min` (0 to 7, 0 when left out) and an optional `max` (at least `min`, at most 7). The week's meals of that kind number between them. The recipe meals already planned that week and the kept picks count, as they do for the week points of ADR 0076 point 6; leftovers and eating out do not.
   2. `Day`: a day being proposed for, and a kind. That day's pick is of the kind. A day with a kept pick cannot carry one.
   3. `UseFood`: a catalogue food id. Recipes with that food among their matched lines are preferred.
   4. `AvoidFood`: a catalogue food id. A recipe with that food among its matched lines is no candidate for any night, and no alternate.

   A request that breaks these shapes is refused with `proposal-preference-invalid` (400), one problem for every case: more than 12, fields that do not fit the kind, a count outside 0 to 7 or a `max` under the `min`, a `Day` for a day not being proposed for or with a kept pick, a tag the household has no recipe with, a food not in the catalogue. The Domain checks the shape (`WeekPreferences.Problem`); the handler checks the tag and the food, which need the household's tags and the catalogue, and gives each tag the household's spelling.

3. **The solver keeps them as points, never as a filter** (the one exception is point 2.4). All in `WeekProposalScoring`, integers only, with the other tables:
   1. `PreferencePoints` is 100, larger than any other point, so a preference is given up only when no recipe allows it.
   2. `Nights`: when a meal joins the week, it earns 100 if it is of the kind and fewer than `min` meals of the kind are already placed, and costs 100 if it is of the kind and `max` or more are placed. Summed over the week this is 100 times the shortfall to the minimum and the excess over the maximum, up to a constant, in whatever order the meals were added, so the beam search sees it while it builds the week. A `max` of 0 costs 100 for every meal of the kind.
   3. `Day`: a pick of the kind on that day earns 100.
   4. `UseFood`: a recipe that uses any food asked for earns `UseFoodPoints`, 3, once per recipe however many of the foods it uses. It is a night point, so it is in a candidate's points like a verdict.
   5. Night rules run first and unchanged. A preference never makes a recipe pass `NightRules`; an allergy, a time limit and two refusals stay filters, and the preference then comes back not met.

4. **The cut.** The solver offers a night its 40 best recipes by night points. A kind that a preference asks for may have none among the 40: the only soups may have been refused, or be new. So for each `Nights` preference and each `Day` preference on that night's day, the 5 best recipes of that kind that passed the night's rules (by night points, ties by `WeekTieBreak`) are always among the night's candidates, beyond the 40. A night's candidates are then at most 40 plus 5 for each such preference. A kept night keeps its one candidate.

5. **Alternates** are scored with the preference points against the rest of the week with the night's pick taken out. So an alternate of a night with a `Day` preference is of that kind where a candidate allows, and where a `Nights` minimum depends on a pick, an alternate of that kind keeps the 100 points and the other alternates do not.

6. **Determinism** is unchanged: the same facts give the same answer, ties by `WeekTieBreak`.

7. **The answer** gains, for each preference in the order asked, whether the proposed week meets it. `Nights`: met when the count of the week's meals of the kind (planned, kept and picked) is within the limits, with the count as `found`. `Day`: met when that day's pick is of the kind. `UseFood`: met when at least one pick, proposed or kept, uses the food. `AvoidFood`: always met, as the food is never proposed; a kept pick that has the food stays, since a person kept it. The answer carries the household's spelling of a tag and the food's catalogue name, so a sheet can word it.

8. **Reasons.** `WeekProposalReasons` gains one phrase for a pick that earned preference points, first among its reasons and still at most 3: "You asked for soup" (the tag's label in lower case), "You asked for seafood" (a group: meat, poultry, seafood, legumes, eggs), "You asked for a meatless meal", "Uses the spinach you asked for". A pick earned them when it is on a `Day` preference's day and of its kind, or is among the first `min` meals of a `Nights` kind in the week (planned meals first, then picks in date order, the order the search adds them in), or uses a `UseFood` food. The first such preference in request order gives the phrase. An alternate gets one by the same rule against the rest of the week. A kept pick has no reasons, as before.

9. **Transports.** The HTTP proposal request and the MCP tool `propose_week_plan` take `preferences`, a flat list: `kind` (`nights`, `day`, `use-food`, `avoid-food`), and the fields that kind uses: `meal` (`{ tag }`, `{ group }` or `{ meatless: true }`), `min`, `max`, `day`, `foodId`. A `meal` that names none of the three or more than one is a wrong shape. The answer repeats each with `met`, `found` for `nights`, and `foodName`. The MCP answer also gives each a one-line summary.

10. **The Suggest sheet only shows what came back.** One line per preference with a met or not-met mark ("One soup night", "Seafood on Friday", "Use spinach", "No mushroom"), the new reason phrase among the others, and the same preferences sent back on "Suggest others". A `Day` preference whose day has a kept pick or is no longer being chosen is not sent back, since it would be refused. There is no input for preferences: the wish box of issue 313 is where they will be written.

## Costs accepted

1. A preference can be given up. 100 points outweigh every other point, not the night rules, and not a library that has no recipe of the kind: a request for three soups in a library of one soup comes back not met, with a full week. That is the answer's job to say.
2. The cut adds up to 5 candidates for each preference on each night, so a request with twelve `Nights` preferences scores up to 40 + 60 candidates a night. A week of 7 days stays at most 7 x 200 x 100 scored steps.
3. `Day` and `Nights` preferences score the recipes' kinds at the moment each meal joins the week; a kind a recipe has only through ingredient lines the catalogue does not recognise is not seen. A recipe with no recognised lines counts as meatless.
4. A tag is only a label a person typed. "Soup" is what the household calls it; the same dish tagged "stew" is another kind.
5. `UseFood` is 3 points, as large as a verdict: it breaks ties between recipes that are otherwise close and does not drag in a refused recipe. A person who must have the spinach uses a `Nights` preference on a tag, or picks it by hand.
6. A kept pick's `Day` preference is dropped from the next request by the sheet, so its line leaves the list once the pick is kept. The pick stays, and the preference is met by it.
7. `AvoidFood` does not remove a kept pick or a planned meal that has the food.

## Not chosen

1. **Preferences as filters.** A kind with no recipe would leave nights empty, and a wish would break a week.
2. **Preference points small enough to be traded against variety.** A wish a person made would give way to a 4-point protein rule.
3. **One preference kind with a free expression** such as "at least one soup and no fish on Monday". It needs a parser and a way to refuse it; the four kinds are what the wish box of issue 313 turns text into.
4. **Counting leftovers and eating out toward `Nights`.** They carry no recipe, so no tag and no group.
5. **Raising the 40 for everyone.** The cut costs nothing when there is no preference.
