# Planner model evaluation

Measures what a model does for the two jobs of issue 313 ([ADR 0076](../../doc/decisions/0076-the-week-solver.md) point 10) before anything is built: turning a member's free-text wishes into structured preferences, and writing one short line per picked meal from the facts the solver used. It scores by code only; no model judges a model. Nothing here is part of the product or the solution.

It calls the product's own `IModelGateway` (`KungFood.DataSources.Models` with the Bedrock provider), so schema checking, routing and "unavailable" are the product's. Both calls are routed as the existing `ExtractRecipe` capability, so no product code changes: whatever model `Models:Routing:ExtractRecipe:Bedrock` names (the built-in `global.anthropic.claude-haiku-5-5` at $0.10 and $0.50 per million tokens when none is set) answers both.

## Run

```
dotnet run --project tools/planner-model-evaluation -- --model-config default [--only wishes|explanations] [--limit N] [--out <folder>]
dotnet run --project tools/planner-model-evaluation -- --dry-run
```

**Without `--dry-run` this makes real, billed model calls**, one at a time: 104 wish calls and 24 explanation calls. `--limit N` takes the first N cases of each suite, so `--limit 3` is 6 calls. `--dry-run` uses a stand-in model with canned answers (some right, some wrong, one not in the schema, one unreachable), so the scoring and report can be tried at no cost; it makes no network call.

`--model-config` names a preset in `model-configs.json` (`default`: Bedrock, region `us-east-1`) or is a path to your own `.json` file with the same shape as one preset. Environment variables are read over it, with the same keys as the product (`__` for `:`).

## Environment variables for Bedrock

Credentials come from the AWS default chain on the first call, or from a named profile.

| Variable | Meaning |
|---|---|
| `Models__Bedrock__Region` | Region of the endpoint. The `default` preset sets `us-east-1`. |
| `Models__Bedrock__Profile` | A profile of the shared AWS config to take credentials from. Without it, the default chain (`AWS_PROFILE`, `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY`, and so on). |
| `Models__Routing__ExtractRecipe__Bedrock__Model` | Another model id for both calls. Needs the next two as well. |
| `Models__Routing__ExtractRecipe__Bedrock__InputPerMillionUsd` | Its input price. |
| `Models__Routing__ExtractRecipe__Bedrock__OutputPerMillionUsd` | Its output price. |
| `Models__MaxOutputTokens`, `Models__RequestTimeout` | Optional; the product's defaults are 4096 and `00:01:30`. |

Only Bedrock is wired. The model must have access enabled in the Bedrock console.

## Output

The `--out` folder (default `planner-evaluation/<time>`) gets `results.json` (every case, its call, its score and the typed answer) and `summary.md`. The gateway does not keep the model's raw text, so a not-in-schema answer has only its reason. A dry run also writes `schemas.json`, the JSON schemas the gateway sends.

## The cases

`cases/wishes.json` holds invented wishes with the preferences the instructions say they give (`kind|tag-or-group|...`, a dash for no upper limit) and how many parts must go to `notUnderstood`. The 24 explanation weeks are built in code by running the real `WeekProposer` on an invented library of 47 recipes and 48 foods (`InventedLibrary`), so the reasons and shared fresh foods are the solver's own.

## What the scores mean

- Wishes: the answer must match the schema; the preference set must equal the expected one (order ignored, tags and foods compared ignoring case; a second figure folds plurals). A tag outside the household's, minutes not in the wish text or the fixed mapping (quick 30, half an hour 30, an hour 60), and a day not being planned are errors. In refusal and mixed cases no preference may be about anything the expected answer is not about.
- Explanations: one line per picked day and no other day; at most 120 characters; every number is in that day's facts; no food word of the invented list appears that is not in that day's facts or links; no banned word (safe, allergy, healthy and similar) and no suggestion word (instead, swap, try and similar); no other day named; and the share of lines that are only the code's reasons again.
