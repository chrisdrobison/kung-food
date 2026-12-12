# KungFood.Web.Tests

Tests of the API host, run in process through `Microsoft.AspNetCore.Mvc.Testing`. No Docker and no database: the host is built with its infrastructure replaced.

## References

`KungFood.Web` (it sees internals through `InternalsVisibleTo`).

## Rules

1. `OpenApiContract` compares the served document with `src/web/openapi.json`. Update the file in the same change as the API ([hard rule 15](../../CLAUDE.md#hard-rules)); the command is in [CLAUDE.md](../../CLAUDE.md#commands).
2. A test that needs a real database or the AppHost belongs in `KungFood.Integration.Tests`.
3. This tier tests the HTTP edge: the status code and problem type of each refusal (one test per refusal per endpoint), wire JSON, request binding, headers, sign-in, policies, CSRF, isolation, OpenAPI and MCP. A domain rule, its variations, a walk through states or a calculation is a Spec in `KungFood.Specs`; do not repeat it here.
4. Repository fakes come from `KungFood.Testing`, one per port. Do not write one here, nested or not. `BuiltSite` registers `InMemoryHouseholdRepository.WhereEveryHouseholdExists()`, so any household id works and every account belongs to it; a test about membership registers a plain `InMemoryHouseholdRepository` and adds its households. `HouseholdOfTwo.Add` registers a member and an eater with no login.

## Where things go

One file per behaviour: `ProtectingTheApi.cs`, `ServingTheWebApp.cs`, `ApiDocumentation.cs`. `BuiltSite.cs` builds the host.

`RecipePhotosOverTheApi.cs` drives the photo controller with the real image processor on fixtures: the 202, the problems, the served variant's headers, the wire JSON with and without a photo, and another household's 404. `BuiltSite` sets the AVIF effort to 0, the fastest: these tests need the variants to exist, several are made at once, and the encoder itself is the Imaging tier's subject.

## Run

```
./build.ps1 Test-Web
```

`SearchingRecipesOverTheApi.cs` checks the wire shape of `GET .../recipes` with and without `q`, `match` on the item, and the `recipe-search-too-long` problem.

`LiveShoppingListOverTheApi.cs` connects a real SignalR client (WebSockets, no negotiation) to the in-process host, signed in by a test authentication scheme that reads an `X-Test-Account` header (`TestAccountAuthentication.cs`) with an `InMemoryHouseholdRepository` holding the two households for the household member policy: a member receives `{entity, version}` after another changes the list, another household's member receives nothing and cannot connect (404), and a signed-out caller cannot (401).
