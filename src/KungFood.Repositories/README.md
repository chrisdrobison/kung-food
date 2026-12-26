# KungFood.Repositories

The ports: interfaces the handlers use to reach storage and other outside systems, written over Domain types and native .NET types.

## References

`KungFood.Domain` and `KungFood.Kitchen`. It resolves no package at all (`Repositories_resolves_no_packages_at_all`) and declares only interfaces (`KungFood_Repositories_declares_only_interfaces`).

## Rules

1. A flat folder, one interface per file ([hard rule 13](../../CLAUDE.md#hard-rules)).
2. A method over household data takes `Guid householdId`. One that works outside a household is listed with a reason in `HouseholdScopeAllowList.cs` (`Every_port_method_takes_the_household_id_or_is_in_the_allow_list`).
3. Implementations live in a [data source](../DataSources/KungFood.DataSources.Postgres/README.md), never here.

## Where things go

`IEaterRepository.cs`, `IRecipeRepository.cs`, `IInvitationRepository.cs`, `IAccessTokenRepository.cs` (only the hash of a token's secret; `FindAsync` is exempt from the household rule like invitations), `ICalendarFeedRepository.cs` (only the hash of a feed's secret; `FindHouseholdAsync` is exempt from the household rule like invitation acceptance), `IImportRepository.cs`, `IBlobStore.cs`, `IImageProcessor.cs`, `IDocumentPictureReader.cs` and `IRecipePageReader.cs` (both work on what they are handed, so they are exempt from the household rule in `HouseholdScopeAllowList.cs`) `IDocumentTextReader.cs` (takes the text out of the file bytes it is handed, so it is exempt too), `IPageFetcher.cs` (fetches a public URL and keeps nothing, so it is exempt too), `IModelGateway.cs` (sends text to a model and keeps nothing, so it is exempt too), `IPublicWeb.cs` (reaches public addresses only and keeps nothing, so it is exempt too) and `IModelUsageRepository.cs` (a household's model calls and what they cost). A port with an adapter has one contract in [`tests/KungFood.Testing`](../../tests/KungFood.Testing/README.md), run against an in-memory fake and against the real adapter.

## Tests

```
./build.ps1 Test-Specs
./build.ps1 Test-Imaging
./build.ps1 Test-Integration
```

The second needs Docker.

`IRecipeRepository.SearchAsync` returns the household's recipes that match a text, best first and cut to a limit, each with where it matched unless the title did ([ADR 0037](../../doc/decisions/0037-recipe-search.md)). The port says nothing of how: Postgres uses full-text and trigrams, the in-memory fakes a substring.

`IFoodCatalogue` gives the shared food catalogue; it takes no household because the catalogue holds none ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
