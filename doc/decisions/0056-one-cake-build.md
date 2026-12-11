# 0056: One Cake build for CI and local runs

Date: 2026-12-11. Status: accepted.

## Context

Issue 217. The build and test commands were written twice, by hand: once in `.github/workflows/ci.yml` and once in `CLAUDE.md`, which people and agents copy from. The two had drifted. CI built Release and local runs Debug; the FoodWeights tests were not in CI; hiding the machine's cloud credentials from the Web host tests was a habit of the local runs only; the rule that the Integration and Acceptance tiers fail beside a running system lived in memory, not in a script.

## Decision

1. **Every check is a target of one Cake build.** `build/build.cs` is a file-based Cake SDK build (`#:sdk Cake.Sdk`, version pinned in that line). It has one target per check: `Build`, one `Test-*` per test tier, `Web-Checks`, `Install-Browser`, `Generate-Api`, `Run`, and the groups `Test-Fast`, `Test-Docker`, `Default` and `All`. `./build.ps1 --description` lists them.
2. **`build.ps1` at the root runs a target.** It is a few lines: it turns a first bare word into `--target`, runs `dotnet build/build.cs` from the root and passes the exit code on. PowerShell is already needed by Playwright's installer, so it adds no new tool. There is no `build.sh`; a second wrapper is a second thing to keep the same.
3. **CI calls the same targets.** Each job in `ci.yml` sets up its tools and caches, then runs one `./build.ps1 <Target> --configuration Release`. Jobs stay separate so they run side by side and fail by name. What stays in the workflow is only what belongs to GitHub: tool setup, caches, the step summaries and the upload of results. Hard rule 18 in `CLAUDE.md` says so.
4. **The targets carry the rules that were habits.** `Test-Web` and `Test-Models` hide the machine's AWS credentials from the tests. `Test-Integration` and `Test-Acceptance` refuse to start when an AppHost system is running. `Test-Integration`, `Test-Acceptance` and `Web-Checks` run `npm ci` first. `Test-Architecture` restores the solution first.
5. **Configuration is an argument.** Debug by default, as local runs were; CI passes `--configuration Release`, as it did.
6. **The tools are run as processes.** The targets start `dotnet`, `npm` and `pwsh` with the same arguments the workflow used, not Cake's typed `DotNetTest`, because the tests run on Microsoft.Testing.Platform with `dotnet test --project`.
7. **The FoodWeights tests join CI** as their own job. `tests/KungFood.Acceptance/install-browser.sh` is removed; `Install-Browser` does its work.

## Costs accepted

1. The first run of the build on a machine compiles the script (a few seconds) and restores Cake's packages.
2. Each CI job now needs the .NET SDK, the Web checks job included.
3. `dotnet ef` and `tools/food-weights` are not targets: they take arguments by hand and check nothing.
4. The per-module READMEs still show a plain `dotnet test --project` line for their own tier where they had one. Those lines work, but the target is the way to run a check.
5. Nothing enforces hard rule 18 by test.
