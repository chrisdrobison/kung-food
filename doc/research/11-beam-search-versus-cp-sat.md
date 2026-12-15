# 11: The beam search versus CP-SAT

Measured on 2026-12-14 for issue 321. Throwaway code in `tools/solver-comparison/`, run with `dotnet run -c Release --project tools/solver-comparison -- --sizes 30,100 --checks` (flags: `--sizes`, `--checks`, `--determinism-only`, `--quick`). Not a check, not in the solution.

## Question

How often, and by how many points, is the beam search's week worse than the provably best week under the same points? How long does each take? The owner decides from this whether CP-SAT becomes the default solver.

## Method

- Libraries are invented and seeded (a small LCG, no `Random`). Sizes 30, 100, 300, 3,000 recipes. 55% of recipes were never cooked (2 night points, all tied); the rest have a verdict and a recency, giving -12 to 11. 0 to 2 protein groups with a skew (meat and poultry common). 2 to 6 fresh foods each, drawn from a pool of 60 with a skew to a few common ones. 5% of recipe and night pairs are removed so nights differ.
- Set A: 7 nights, nothing planned (50 seeds per size). Set B: 5 nights, 2 planned meals and 1 kept pick (30 seeds). Set C: 7 nights, 2 leftovers nights (30 seeds). 330 instances per size.
- Three solvers per instance, plus one extra:
  - `WeekSolver.Solve` as it is (beam 200, 40 per night).
  - CP-SAT over the same 40 per night ("cp40").
  - CP-SAT over all candidates of every night ("cpAll").
  - Extra, "cpHint": cpAll given the beam's week as a hint, which is how a beam fallback would sit beside CP-SAT.
- Every answer is scored by one function (night points plus `WeekProposalScoring.ForJoining` accumulated over the week, planned meals included). No solver's own objective is trusted. One worker, `random_seed` 1, `linearization_level:2`, 10 s limit. Time includes building the model. The beam's cut to 40 is not counted in cp40's time.
- Encoding: one bool per night and candidate, one pick or a leftovers night per night, each recipe at most once, kept pick fixed. Leftovers: a bool per night, a source bool per (earlier night, night) pair 1 to 3 days apart, each leftovers night has one source and each source one leftovers night. Protein: a bool per night and group; a bool per pair of following days that is forced to 1 when both share a group (-4); a counter per group that is at least picks plus planned minus 2 (-3 each). Fresh foods: a bool per recipe in the week; for each food an exactly-one over "used by k recipes" (k 0 to 7) worth k(k-1)/2 points, which counts every pair once per shared food; the cap of 3 per pair is restored with a penalty for each pair of recipes sharing 4 or more foods (shared minus 3), taken when both are in the week. Planned meals are folded into each candidate's coefficient.
- Checks that passed: on 75 tiny libraries (9 recipes, all three sets) CP-SAT's optimum equals an exhaustive search. Every CP-SAT answer is a valid week. A proven CP-SAT objective equals the scored points. No beam week ever scored above a proven optimum. On libraries under 40 recipes cp40 equals cpAll. A first encoding (a bool per food and night pair) could not prove even 9 recipes in 10 s; it was replaced by the one above.

## Package

- `Google.OrTools` 9.15.6755 restores from nuget.org on .NET 11.0.100, macOS arm64, and solves a trivial model (`Optimal`). The managed library has `net462` and `net8.0` assets; the `net11.0` project uses the `net8.0` one.
- Native binaries come as separate runtime packages that restore alongside: `linux-x64` (68 MB), `linux-arm64` (76 MB), `osx-arm64` (55 MB), `osx-x64` (56 MB), `win-x64` (71 MB). Each holds the solver, Abseil, protobuf, SCIP, HiGHS and others. There is no musl (Alpine) build.
- The Linux libraries need at most glibc 2.26 (x64) and 2.23 (arm64) by their symbol versions. Not run on Linux: no container was built, so the Linux claim is read from the package, not tested.

## Results

Points gap = best week minus the beam's, in the same points. "Best" for the top table is the best week any run found; it is exact only where noted.

### Beam against the best week over its own 40 per night (exact)

CP-SAT proved the optimum over the 40 per night. The gap is the beam search alone.

| Set | Recipes | Instances | Proved | Beam matched | Mean / max gap (points) | Largest gap, share of best |
|---|---|---|---|---|---|---|
| A | 30 | 50 | 50 | 45 | 0.16 / 2 | 4.1% |
| A | 100 | 50 | 43 | 40 | 0.21 / 6 | 8.8% |
| A | 300 | 50 | 44 | 43 | 0.02 / 1 | 1.4% |
| A | 3,000 | 50 | 39 | 38 | 0.03 / 1 | 1.1% |
| B | 30 / 100 / 300 / 3,000 | 30 each | 30 each | 30 / 30 / 30 / 30 | 0 / 0 / 0 / 0 | 0% |
| C | 30 / 100 / 300 / 3,000 | 30 each | 30 each | 30 / 30 / 29 / 30 | 0 / 0 / 0.03 (max 1) / 0 | 0 / 0 / 2.2% / 0 |

On libraries of 30 recipes the cut to 40 removes nothing, so this is also the full gap: 45 of 50 matched, never more than 2 points behind.

### Beam against the best week any run found (all candidates)

Exact only for the 30-recipe rows and for 100B (27 of 30 proved). Elsewhere the best found is a floor: cpAll never proved optimality for sets A and C at 100 or more recipes, and its bound stayed 13 to 68 points above what it found (mean, where it stopped on the limit).

| Set | Recipes | Beam = best | Mean / max gap (points) | Mean / max share of best |
|---|---|---|---|---|
| A | 30 | 45 / 50 | 0.16 / 2 | 0.3% / 4.1% |
| A | 100 | 15 / 50 | 2.74 / 8 | 3.8% / 10.4% |
| A | 300 | 39 / 50 | 0.68 / 7 | 0.9% / 9.2% |
| A | 3,000 | 49 / 50 | 0.02 / 1 | 0.0% / 1.1% |
| B | 30 | 30 / 30 | 0 / 0 | 0% |
| B | 100 | 14 / 30 | 0.90 / 4 | 2.0% / 10.0% |
| B | 300 | 22 / 30 | 0.57 / 6 | 1.0% / 9.2% |
| B | 3,000 | 29 / 30 | 0.07 / 2 | 0.1% / 3.7% |
| C | 30 | 30 / 30 | 0 / 0 | 0% |
| C | 100 | 22 / 30 | 0.43 / 4 | 1.0% / 8.9% |
| C | 300 | 29 / 30 | 0.03 / 1 | 0.1% / 2.2% |
| C | 3,000 | 30 / 30 | 0 / 0 | 0% |

At 3,000 recipes cpAll found no week at all in 50 of 50 (A), 12 of 30 (B) and 19 of 30 (C) runs, and the hinted run never beat its hint by more than 2 points. So the 3,000 rows say nothing about what cpAll could reach.

### The cut to 40 against all candidates (a floor, not exact)

Among instances where cp40 was proved optimal, how many had an all-candidates run (cpAll or cpHint) find a strictly better week. These are lower bounds on the cost of the cut.

| Set | Recipes | Better week found | Mean / max points better (over proved instances) |
|---|---|---|---|
| A | 30 | 0 of 50 | 0 / 0 (nothing to cut) |
| A | 100 | 29 of 43 | 2.44 / 7 |
| A | 300 | 8 of 44 | 0.59 / 7 |
| A | 3,000 | 0 of 39 | none found |
| B | 100 | 16 of 30 | 0.90 / 4 |
| B | 300 | 8 of 30 | 0.57 / 6 |
| B | 3,000 | 1 of 30 | 0.07 / 2 |
| C | 100 | 8 of 30 | 0.43 / 4 |
| C | 300 | 0 of 30 | 0 |
| C | 3,000 | 0 of 30 | none found |

At 100 recipes most of the beam's loss is the cut, not the beam: the beam matched the proven 40-optimum in 40 of 43 set A instances, yet it was 2.74 points behind the best found on average.

### Time (milliseconds, median / worst; limit hits out of instances)

| Set, recipes | Beam | cp40 | cpAll | cpHint | Limit hits cp40 / cpAll / cpHint |
|---|---|---|---|---|---|
| A 30 | 36 / 42 | 518 / 1,744 | 498 / 2,379 | 243 / 1,387 | 0 / 0 / 0 of 50 |
| A 100 | 61 / 278 | 3,760 / 10,009 | 10,002 / 10,008 | 10,002 / 10,022 | 7 / 50 / 50 of 50 |
| A 300 | 60 / 279 | 3,637 / 10,004 | 10,004 / 10,033 | 10,004 / 10,024 | 6 / 50 / 50 of 50 |
| A 3,000 | 73 / 262 | 5,280 / 10,005 | 10,051 / 10,161 | 7,594 / 7,693 | 11 / 50 / 50 of 50 |
| B 30 | 17 / 21 | 80 / 304 | 69 / 326 | 48 / 152 | 0 / 0 / 0 of 30 |
| B 100 | 29 / 48 | 446 / 1,898 | 4,947 / 10,001 | 2,434 / 10,001 | 0 / 3 / 1 of 30 |
| B 300 | 30 / 44 | 828 / 1,915 | 10,003 / 10,014 | 10,003 / 10,013 | 0 / 28 / 27 of 30 |
| B 3,000 | 36 / 67 | 815 / 3,337 | 10,049 / 10,092 | 10,053 / 10,211 | 0 / 30 / 30 of 30 |
| C 30 | 120 / 129 | 508 / 1,140 | 532 / 1,461 | 264 / 759 | 0 / 0 / 0 of 30 |
| C 100 | 186 / 203 | 3,383 / 9,336 | 10,002 / 10,008 | 10,002 / 10,008 | 0 / 30 / 30 of 30 |
| C 300 | 185 / 206 | 3,391 / 7,387 | 10,005 / 10,009 | 10,004 / 10,012 | 0 / 30 / 30 of 30 |
| C 3,000 | 175 / 268 | 5,281 / 8,362 | 10,056 / 10,096 | 7,320 / 7,643 | 0 / 30 / 30 of 30 |

The cpHint runs at 3,000 recipes in sets A and C ended near 7.5 s with a feasible, unproved answer, not at the limit. A single rerun of one instance with logging ran to the full 10 s. The cause was not found. Four processes ran in parallel on a 10-core machine, so timings carry some noise.

More time did not help: three 100-recipe set A instances given 120 s still stopped at bounds of 103, 107 and 104 against 67, 72 and 67 found.

Time-limit gap (mean of best bound minus best found, where it stopped on the limit): cpAll A 100: 38.9, A 300: 68.2; C 100: 31.1, C 300: 55.4; B 300: 18.2. cp40: 24 to 26 on the few that stopped.

## Examples where the beam lost

Recipe labels are invented; `[...]` are protein groups, `np` the night points, `fresh` the fresh foods. All three are the cost of the cut to 40: the beam equals the proven 40-optimum, an all-candidates run found more.

**100 recipes, set A, seed 3.** Beam 68, best found 74, optimum over 40 per night 68. Beam: night points 28, week points 40. Best: night points 24, week points 50.

| Night | Beam | Best found |
|---|---|---|
| Mon | R81 [Legume] np 4 | R78 [] np 6 |
| Tue | R97 [Meat] np 4 | R81 [Legume] np 4 |
| Wed | R78 [] np 6 | R61 [] np 2 |
| Thu | R91 [Meat] np 2 | R91 [Meat] np 2 |
| Fri | R32 [Egg] np 4 | R46 [Poultry] np 2 |
| Sat | R47 [Legume] np 4 | R32 [Egg] np 4 |
| Sun | R18 [Egg] np 4 | R47 [Legume] np 4 |

The best week gives up 4 night points (R61 and R46 at 2 points) to share fresh foods F0, F4 and F9 across more pairs of nights.

**300 recipes, set A, seed 3.** Beam 69, best found 76, optimum over 40 per night 69. Beam: night points 38, week points 31. Best: night points 22, week points 54.

| Night | Beam | Best found |
|---|---|---|
| Mon | R209 [Meat] np 4 | R103 [Meat] np 2 |
| Tue | R255 [] np 7 | R241 [] np 2 |
| Wed | R247 [Meat] np 4 | R293 [] np 2 |
| Thu | R222 [Poultry+Seafood] np 7 | R134 [Poultry] np 2 |
| Fri | R160 [] np 5 | R247 [Meat] np 4 |
| Sat | R206 [] np 4 | R222 [Poultry+Seafood] np 7 |
| Sun | R133 [] np 7 | R191 [] np 3 |

All seven of the best week's meals share F0 and F8; the beam's week shares few foods across the week. It gives up 16 night points for 23 week points.

**300 recipes, set B (2 planned meals on Tue and Thu, kept pick on Sun), seed 15.** Beam 59, best found 65, optimum over 40 per night 59.

| Night | Beam | Best found |
|---|---|---|
| Mon | R7 [Meat] np 6 | R245 [Poultry] np 6 |
| Wed | R54 [] np 4 | R54 [] np 4 |
| Fri | R245 [Poultry] np 6 | R137 [Poultry] np 2 |
| Sat | R26 [] np 6 | R169 [Meat] np 2 |
| Sun (kept) | R261 [] np 2 | R261 [] np 2 |

Same shape: lower night points, more shared fresh foods (F0, F1 and F3 recur across the best week's meals).

## Determinism

- The same CP-SAT model and seed run twice gave the same week (30-recipe instance, proved optimal).
- Seed 1 against seed 2 gave different weeks of equal points on all 20 30-recipe instances tested. Many weeks share the best score: the same recipes on different nights, and interchangeable recipes.
- Adding a tiny second objective term fixes that. Each (recipe, night) gets a fixed 15-bit weight from a hash of the week hash of the recipe (`WeekTieBreak.Key`) and the night; the points are multiplied by a constant above the largest possible sum of weights (7 x 32,768) so the points always win. With it, seeds 1 and 2 chose the same week on 20 of 20 instances. The weight must depend on the night, not only on the recipe: a first try keyed on the recipe alone still differed on 20 of 20, since moving the same recipes between nights keeps the sum.
- That is a unique choice made by hashing, not the beam's tie-break. The beam breaks ties by the lexicographically smallest list of recipe keys by night. Reproducing exactly that in CP-SAT needs a second solve with the points fixed at the optimum and a minimisation by night in turn, or weights that grow by night (a product of ranks, which overflows at 3,000 recipes). Not tried.
- A run that stops on the time limit gives whatever it had found then; it is not repeatable across runs or machines, since the limit is wall time. Only a proved optimum with the tie term is.

## Limits of the measurement

- Invented libraries. The shape of night points, protein groups and fresh foods was guessed from the scoring table, not read from a real library. The fresh pool of 60 with a skew makes sharing frequent, and sharing is where the beam loses. A real library with more varied foods may show less (or more).
- Night points are the same for a recipe on every night except for the 5% removed pairs. Real recency and time budgets vary by night.
- The points are the untuned ones of ADR 0076. A different table would change the gaps.
- One machine (macOS arm64, 10 cores), four runs in parallel, one worker, 10 s. CP-SAT with several workers or a better model may prove more. The encoding is mine; a tighter one may prove the 100-recipe case, which this one could not even in 120 s.
- At 100 or more recipes, sets A and C, no all-candidates optimum was proved, so the exact gap to the best week is unknown there. The tables give a floor (what was found) and the solver's bound.
- The leftovers rule is modelled as a general matching of sources; the beam uses the earliest unused source. The beam gave the requested leftovers nights in every instance.
- Time includes model building for CP-SAT and not the candidate cut. No Linux run.

## What this suggests

- On the beam's own 40 per night, over the 416 instances where CP-SAT proved the optimum, the beam matched it in 97% (405) and was within 1 point in 99%. The worst was 6 points (8.8% of the best week).
- Most of the points the beam leaves are in the cut to 40 per night: at 100 recipes an all-candidates run found a better week than the proven 40-optimum in 29 of 43 set A instances, by up to 7 points.
- CP-SAT over the 40 per night took a median of 0.08 to 5.3 s against the beam's 17 to 186 ms, and hit the 10 s limit in 6 to 11 of 50 set A instances at 100 to 3,000 recipes. Over all candidates it hit the limit in nearly every instance of 100 or more recipes, and at 3,000 recipes it often found no week.
- Weeks are then not repeatable unless the run ends on a proved optimum plus a tie term.
