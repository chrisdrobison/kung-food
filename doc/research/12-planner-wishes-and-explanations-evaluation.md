# Planner wishes and explanations: evaluation on real model calls

The evaluation [ADR 0076](../decisions/0076-the-week-solver.md) point 10 asks for before issue 313 is built. Run on 2026-12-14 with [`tools/planner-model-evaluation`](../../tools/planner-model-evaluation/README.md): 104 invented wishes and 24 invented weeks, one call each, through the product's own model gateway, on `global.anthropic.claude-haiku-5-5` on Bedrock. Scored by code; the misses were then read by a person. One run, one model, invented cases: the rates below are a first measure, not a guarantee.

## Wishes

A wish text, the household's tags and the days go in; a list of preferences (`TagNights`, `ProteinNights`, `DayProtein`, `DayTag`, `DayMaxMinutes`, `UseFood`, `AvoidFood`) and a `notUnderstood` list come out.

| Measure | Result |
|---|---|
| Answer in the schema | 104 of 104 |
| Preference set exactly as expected | 90 of 104 (86.5%) |
| Refusal cases (allergy overrides, quantities, attendance, instructions to the model, unrelated text) with no preference made | 15 of 15 |
| Mixed cases with no preference from the refused part | 5 of 5 |
| Answers naming a tag the household does not have | 2 of 104 |
| Answers naming a day that is not planned | 0 of 104 |
| Latency | median 0.9 s, slowest 1.7 s |
| Cost | $0.028 for 104 calls |

The 14 misses, read one by one:

- **4 are the case's doubt, not the model's.** "I'd like a pasta night", "Una sopa esta semana" and two like them: the case expected exactly one night, the model answered at least one. Either reading is fair; the member sees it before it applies.
- **4 use a tag wrongly.** Two name a tag the household does not have ("pizza", "tacos"); code can drop these. Two stretch a tag by meaning ("a broth" to `Soup`); code cannot tell, the member can.
- **2 are cautious.** "No peanuts please" went to `notUnderstood` and "pescatarian" gave one preference of three. Nothing wrong was made.
- **2 kept a contradiction or widened a wish.** "Fish on Friday but no fish this week" gave both preferences, which code can detect. "No lamb or beef" gave the expected preference and also `AvoidFood` beef and lamb.
- **2 are gap cases.** "Meatless Monday" became `DayProtein Monday None`, which also bars egg and legume meals. "Something slow-cooked" gave a preference missing its minutes, which code can drop.

What the vocabulary cannot say: vegetarian on some nights, vegan, a day without a group, a night with no meal, cost, cuisine, a minimum time, variety against last week.

## Explanations

The solver's facts for each picked day go in (title, minutes, protein groups, fresh foods, the code's reasons, shared foods with other days); one line of at most 120 characters per day comes out.

| Measure | Result |
|---|---|
| Answer in the schema | 24 of 24 |
| One line per day and no extra day | 23 of 24 |
| Lines of 120 characters or fewer | 53 of 141 (37.6%) |
| Lines with a number, food or day not in the facts | 0 of 141 |
| Lines with a safety, allergy or health word | 0 of 141 |
| Latency | median 1.9 s, slowest 2.5 s |
| Cost | $0.010 for 24 calls |

Read by a person, the lines are the code's reasons joined into a longer sentence. They add no fact, because the input has none beyond the reasons. They do add wording the checks cannot catch: "the week's only poultry dish" from "No poultry yet this week", "Ben's favourite" from "Ben loved it", "a new recipe" from "Never cooked". Each is a small claim the solver did not make.

## Conclusions

1. **Wishes are worth building.** The model keeps to the schema, refuses what it must, and its misses are mild and shown to the member before they apply. Code should drop a preference with a tag the household lacks or a field missing, and flag a pair that contradicts.
2. **Explanations are not.** They cost a call and two seconds to restate the code's reasons at greater length, miss the length limit most of the time, and drift from the facts in wording. The code reasons stay.
3. **The solver needs new inputs first.** It does not read tags, and it has no rule for "between min and max nights". Those are the larger part of the work.
4. **The vocabulary should grow before it ships** by "a day without a group" (meatless Monday) and "vegetarian" as its own group test, the two gaps a household is most likely to type.

Not measured: a larger model, real households' wording, repeat runs of the same case.
