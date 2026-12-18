---
title: Testing
description: The test tiers, what goes in each, and why each behaviour is tested once.
---

# Testing

Kung Food tests behaviour, not code. Each behaviour is tested once, in the tier where the test is worth most.

## One behaviour, one home

| Behaviour | Where its test goes |
|---|---|
| A pure rule, such as how a recipe scales or which meals a plan warns about | Specs (Kitchen tests for quantity maths), calling the domain directly |
| A use case: a command or query over stored data | Integration: the real handlers on real Postgres |
| The HTTP edge: a route, its access policy, its status codes and wire shape | Web host: one test per endpoint and mapping, never a domain rule again |
| A person's journey through the app | Acceptance, in a real browser |

There are no fakes of our own repositories. A stand-in is used only for what a test cannot run for real: a model, a fetched web page, the clock. Write the failing test first, and see it fail.

## The tiers

Fastest first. All .NET tiers run with TUnit; the web app uses Vitest.

| Tier | What it proves | Docker | Target |
|---|---|---|---|
| Architecture | Dependencies point inward and the layout rules hold | no | `Test-Architecture` |
| Kitchen | Quantity maths, against the golden tables | no | `Test-Kitchen` |
| Food weights | The USDA weights script, on an invented USDA-shaped folder | no | `Test-FoodWeights` |
| Specs | The domain's pure rules, with no host and no fakes | no | `Test-Specs` |
| Imaging | The image processor on real photos and hostile files | no | `Test-Imaging` |
| Models | The model gateway and providers against stand-ins, with no model call | no | `Test-Models` |
| Page fetcher | The guards on fetching a page, against a local server | no | `Test-PageFetcher` |
| Recipe pages | Reading a recipe from saved pages | no | `Test-RecipePages` |
| Documents | The PDF, Word and Paprika readers, on files the tests build | no | `Test-Documents` |
| Web host | The API host in process: routes, protection, OpenAPI | no | `Test-Web` |
| Web app | Stores, the Kitchen port, pages and UI components | no | `Web-Checks` |
| Integration | Use cases and adapters on the AppHost's real Postgres and blob store | yes | `Test-Integration` |
| Acceptance | A person's journey in Chromium, against the whole system | yes | `Test-Acceptance` |

`./build.ps1 Test-Fast` runs every tier without Docker. `./build.ps1 Test-Docker` runs Integration, then Acceptance. Stop a system you started with `Run` before either, since they start their own.

The [tests README](https://github.com/chrisdrobison/kung-food/blob/main/tests/README.md) has the rules for each tier and where each slice's tests live.

## Goldens and fixtures

- **Kitchen fixtures.** Tables of inputs and expected outputs in `src/fixtures/kitchen`, each row with a reason. The C# engine and its TypeScript port both run every row, so they cannot drift apart. A change to the maths changes a row first.
- **The OpenAPI golden.** `src/web/openapi.json` is the API's contract. The Web host tier fails when the API changes and the file does not; `./build.ps1 Test-Web --update-golden` rewrites it.
- **Invented data.** The repository is public, so recipes, pages and households in tests are made up for them, never taken from anyone's own.

## Acceptance journeys

A journey is a Gherkin feature written in the glossary's words:

```gherkin
Scenario: Two recipes that both need flour make one item that stays ticked after a reload
  Given "Casey Cook" has created an account and is signed in
  And my household has a recipe "Shortbread" that needs 200 "g" of "flour", written "200 g flour"
  ...
```

The AppHost starts the whole system and Playwright drives Chromium, signing in with a virtual passkey. The tests never read the database: they see only what a person sees. There are few journeys, because every rule under them is already tested lower down.

Run `./build.ps1 Install-Browser` once, then `./build.ps1 Test-Acceptance`. Set `ACCEPTANCE_HEADED=1` to watch it.
