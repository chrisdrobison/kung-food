# Solver comparison

Measures the week planner's beam search (`WeekSolver`) against OR-Tools CP-SAT on invented recipe libraries: how often the beam search finds the best week, by how many points it misses, and how long each takes. The findings are in [research 11](../../doc/research/11-beam-search-versus-cp-sat.md). Nothing here is part of the product or the solution; `Google.OrTools` is referenced by this project only.

## Run

```
dotnet run -c Release --project tools/solver-comparison -- --sizes 30,100
```

`--sizes` takes the library sizes to run. A full run of 30, 100, 300 and 3,000 recipes takes over half an hour a size from 100 up, because CP-SAT over every candidate runs to its 10 second limit.
