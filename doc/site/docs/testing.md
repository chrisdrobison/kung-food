---
title: Testing
description: The test tiers, what goes in each, and why each behaviour is tested once.
---

# Testing

Tests target behaviour rather than implementation, and each behaviour is tested once, in the cheapest tier that can prove it.

## Where tests go

| Behaviour | Tier |
|---|---|
| A pure rule, such as recipe scaling or meal-plan warnings | Specs (Kitchen for quantity maths), calling the domain directly |
| A use case: a command or query over stored data | Integration: real handlers on real Postgres |
| The HTTP edge: routing, authorization policy, status codes, wire format | Web host: one test per endpoint and mapping; no domain rules |
| A user journey | Acceptance, in a real browser |

Our own repositories are never faked. Fakes are used only for what a test can't run for real: models, fetched web pages, the clock. Write the failing test first.

## The tiers

Fastest first. .NET tiers use TUnit; the web app uses Vitest.

| Tier | What it proves | Docker | Target |
|---|---|---|---|
| Architecture | Dependencies point inward and the layout rules hold | no | `Test-Architecture` |
| Kitchen | Quantity maths, against the golden tables | no | `Test-Kitchen` |
| Food weights | The USDA weights script, on an invented USDA-shaped folder | no | `Test-FoodWeights` |
| Specs | The domain's pure rules, with no host and no fakes | no | `Test-Specs` |
| Imaging | The image processor on real photos and hostile files | no | `Test-Imaging` |
| Models | The model gateway and providers against fakes; no real model calls | no | `Test-Models` |
| Page fetcher | The guards on fetching a page, against a local server | no | `Test-PageFetcher` |
| yt-dlp | The YouTube video reader, against a stand-in for the program | no | `Test-YtDlp` |
| Recipe pages | Reading a recipe from saved pages | no | `Test-RecipePages` |
| Documents | The PDF, Word and Paprika readers, on files the tests build | no | `Test-Documents` |
| Web host | The API host in process: routes, protection, OpenAPI | no | `Test-Web` |
| Web app | Stores, the Kitchen port, pages and UI components | no | `Web-Checks` |
| Integration | Use cases and adapters on the AppHost's real Postgres and blob store | yes | `Test-Integration` |
| Acceptance | A person's journey in Chromium, against the whole system | yes | `Test-Acceptance` |

`./build.ps1 Test-Fast` runs every tier that doesn't need Docker. `./build.ps1 Test-Docker` runs Integration, then Acceptance; both start their own AppHost, so stop any system started with `Run` first.

The [tests README](https://github.com/chrisdrobison/kung-food/blob/main/tests/README.md) has per-tier rules and where each slice's tests live.

## Goldens and fixtures

- **Kitchen fixtures.** Input/expected-output tables in `src/fixtures/kitchen`, each row with a reason. Both the C# engine and the TypeScript port run every row. Changes to the maths start with a fixture row.
- **OpenAPI golden file.** `src/web/openapi.json` is the API contract. The Web host tier fails when the API and the file disagree; `./build.ps1 Test-Web --update-golden` rewrites it.
- **Test data.** The repository is public, so all recipes, pages and households in tests are invented.

## Acceptance journeys

Journeys are Gherkin features written in glossary terms:

```gherkin
Scenario: Two recipes that both need flour make one item that stays ticked after a reload
  Given "Casey Cook" has created an account and is signed in
  And my household has a recipe "Shortbread" that needs 200 "g" of "flour", written "200 g flour"
  ...
```

The AppHost starts the system and Playwright drives Chromium, signing in with a virtual passkey. Tests assert only on what the UI shows, never on the database. Journeys are few, since the rules beneath them are covered in lower tiers.

Run `./build.ps1 Install-Browser` once, then `./build.ps1 Test-Acceptance`. Set `ACCEPTANCE_HEADED=1` to watch the browser.
