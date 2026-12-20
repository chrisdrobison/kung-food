# 0153: Reference data in one folder, and the USDA download fetched by a build target

Date: 2026-12-20. Status: accepted.

## Context

The app reads six checked-in data files: four written by hand (`foods.json`, `food-usda.json`, `substitutes.json`, `similar-foods.json`) and two generated from the USDA SR Legacy download (`food-weights.json`, `food-nutrients.json`). They sat in `Foods/` and `Pantry/` of the Domain, and the USDA download was a manual step described in a README ([ADR 0046](0046-food-weights.md), [ADR 0152](0152-nutrition-per-serving.md)).

## Decision

1. **One folder.** All six files live in `src/KungFood.Domain/Data/`, embedded as `KungFood.Domain.Data.<file>`. `Data/README.md` lists each with what it holds, where it comes from, its licence, its ADR and how to change it.
2. **Downloads are declared.** `Data/downloads.json` (not embedded) lists each external download with its name, URL, SHA-256, licence and the files made from it. Today: USDA SR Legacy, April 2018, CC0 1.0.
3. **Two build targets.** `Download-Data` fetches each entry into `artifacts/downloads/<name>/` (not committed), checks the SHA-256, unpacks it and skips what a hash marker says is already there. `Generate-FoodData` runs `Download-Data`, then the food-weights tool on the unpacked folder. Neither is part of `Default`, `Test-Fast` or `All`, and no CI job uses them.
4. **A newer release** is a changed URL and hash in `downloads.json`, a run of `Generate-FoodData` and a review of the diff.

## Checks

- `tests/KungFood.FoodWeights.Tests`: the script and the checked-in files, read from the new folder.
- `Generate-FoodData` on the pinned download changes no content of `food-weights.json` or `food-nutrients.json`.

## Not built

A download of anything but USDA, a check in CI that the checked-in files match a fresh download, a script that finds the newest release.
