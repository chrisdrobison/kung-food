# KungFood.Web.Tests

Tests of the API host, run in process through `Microsoft.AspNetCore.Mvc.Testing`. No Docker and no database: the host is built with its infrastructure replaced.

## References

`KungFood.Web` (it sees internals through `InternalsVisibleTo`).

## Rules

1. `OpenApiContract` compares the served document with `src/web/openapi.json`. Update the file in the same change as the API ([hard rule 15](../../CLAUDE.md#hard-rules)); the command is in [CLAUDE.md](../../CLAUDE.md#commands).
2. A test that needs a real database or the AppHost belongs in `KungFood.Integration.Tests`.

## Where things go

One file per behaviour: `ProtectingTheApi.cs`, `ServingTheWebApp.cs`, `ApiDocumentation.cs`. `BuiltSite.cs` builds the host.

`EdgeOnlySite.cs` is the host with nothing behind it: Wolverine's `TestMessageContext` is the bus and answers each message with what the test told it, and a request is signed in by `TestAccountAuthentication`. A migrated slice's endpoints are tested over it, one test per endpoint and mapping (`CookbooksOverTheApi.cs`); what the slice does is not tested here ([tests README](../README.md#one-home-per-behaviour)).

`RecipePhotosOverTheApi.cs` and the import files (`ImportsOverTheApi.cs`, `ImportFilesOverTheApi.cs`, `ImportReadsOverTheApi.cs`, `SavingAnImportOverTheApi.cs`, helpers in `ImportsEdge.cs`) are on `EdgeOnlySite`: the status and problem of each refusal, the wire JSON, the response headers, the multipart binding (a missing or empty part, the bytes and file name reaching the command), the size limit refused before the body is read, and a signed-out and a non-member request for every endpoint. What the handlers do is in `KungFood.Integration.Tests`.

## Run

```
./build.ps1 Test-Web
```

`SearchingRecipesOverTheApi.cs` checks the wire shape of `GET .../recipes` with and without `q`, `match` on the item, and the `recipe-search-too-long` problem.

`LiveShoppingListOverTheApi.cs` connects a real SignalR client (WebSockets, no negotiation) to the in-process host, signed in by a test authentication scheme that reads an `X-Test-Account` header (`TestAccountAuthentication.cs`) with a `MemberRoster` for the household member policy: a member receives `{entity, version}` after another changes the list, another household's member receives nothing and cannot connect (404), and a signed-out caller cannot (401).
