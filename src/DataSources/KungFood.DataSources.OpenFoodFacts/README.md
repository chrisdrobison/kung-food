# KungFood.DataSources.OpenFoodFacts

Asks the public Open Food Facts database what a scanned barcode is, behind `IProductLookup` ([ADR 0141](../../../doc/decisions/0141-barcode-scan-into-the-pantry.md)).

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `ProductLookupOverHttp` implements `IProductLookup`. It is `internal sealed`, registered by `AddKungFoodOpenFoodFacts`, and returns `NotFound` or `Unavailable` for every barcode it cannot read; it throws only for the caller's own cancellation.
2. Only a `Barcode` that passed the domain's check reaches a request path. Redirects are not followed, and one 5-second limit covers the whole call.
3. The request carries the barcode and the field list only, and a `User-Agent` naming Kung Food. Nothing about the household or the member is sent, and nothing is logged.
4. `OpenFoodFacts:Enabled=false` registers `SwitchedOffProductLookup`, which answers `Unavailable` and makes no call. `OpenFoodFacts:BaseUrl` must be https, or http on a loopback host (tests).
5. Names prefer the English fields; categories are the `en:` tags of `categories_hierarchy`, general first. Matching them to a food is the domain's (`BarcodeProductMatch`), never this project's.

## Where things go

`ProductLookupOverHttp.cs` is the adapter, `OpenFoodFactsOptions.cs` the settings, `OpenFoodFactsServices.cs` the registration, `SwitchedOffProductLookup.cs` what is registered when it is switched off.

## Tests

Over HTTP on real handlers and Postgres against `StandInOpenFoodFacts`, in `./build.ps1 Test-Integration` (Docker); the settings rules in `./build.ps1 Test-Web`. Tests never call the real service.
