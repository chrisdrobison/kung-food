# Kitchen golden fixtures

Shared tables that the C# Kitchen engine and the TypeScript port must both pass. These files are the authority: change a row here first, then the code. Each row needs a reason.

Today the files cover US customary volume display (issue 53). Each `us-volume-*.json` file holds `{ "rows": [ ... ] }`. A test runner reads every `*.json` file in this folder and runs every row.

## Row

```json
{
  "id": "issue-ac2-three-quarter-cup-halved",
  "note": "Why this row exists. Optional.",
  "input": { "kind": "exact", "amount": { "n": "3", "d": "4" }, "unit": "cup" },
  "scale": { "n": "1", "d": "2" },
  "tolerance": { "n": "1", "d": "20" },
  "expect": {
    "kind": "exact",
    "low": {
      "form": "measure",
      "exact": true,
      "terms": [
        { "amount": { "n": "1", "d": "4" }, "unit": "cup" },
        { "amount": { "n": "2", "d": "1" }, "unit": "tbsp" }
      ]
    },
    "text": "¼ cup + 2 tbsp"
  }
}
```

The test is: build the quantity from `input`, multiply it by `scale`, display it with `tolerance`, and compare with `expect`.

- **Fractions** are `{ "n": "...", "d": "..." }`, numerator and denominator as strings so large values survive JavaScript. Readers should also accept JSON integers. Fractions are not reduced in the files; compare by value.
- **`input.kind`** is `exact`, `approximate`, `range` or `toTaste`. A `range` also has `to`, the high end, in the same unit. `toTaste` has no `amount` or `unit`.
- **`input.unit`** is a unit code: `tsp`, `tbsp`, `floz`, `cup`, `pt`, `qt`, `gal`. Each is an exact multiple of a teaspoon (1, 3, 6, 48, 96, 192, 768).
- **`tolerance`** is the largest allowed relative error, `|measure - amount| / amount`, as a fraction. Default is 1/20 (5%); leavening and spices use 3/100 (3%). A measure exactly on the edge is accepted.
- **`expect.low`** is the displayed amount (the low end for a range). `expect.high` is present only for a range. Neither is present for `toTaste`.
- **`form`** is `measure` (one or two terms) or `pinch` (no terms, used below 1/8 tsp).
- **`terms`** are at most two, largest first, each an exact amount and a unit code. `exact` is true when the terms add up to the scaled amount with no rounding.
- **`text`** is the display text. Rules: unicode fraction glyphs joined to the whole number (`1½`), `cup` for one or less and `cups` above one, terms joined with ` + `, `a pinch`, `to taste`, a prefix `about ` for approximate, and `low to high` for a range (the unit is named once when both ends are one term in the same unit, as in `1 to 2 tsp`). No kitchen text ever contains a decimal point.

## Decisions recorded here

- Tolerances are 1/20 (default) and 3/100 (strict). See the `snap-tolerance-*` rows.
- A quarter teaspoon scaled by 0.4 is `a pinch`, not 1/8 tsp. See `plan-quarter-tsp-times-0.4`.
