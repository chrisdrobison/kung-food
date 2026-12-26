# KungFood.Models.Tests

Tests of the model gateway and the provider libraries ([ADR 0023](../../doc/decisions/0023-model-gateway.md)). They make no model call and need no Docker, no credentials and no outside network.

## References

The four `KungFood.DataSources.Models*` libraries and the page fetcher's, whose `IPublicWeb` a household's compatible service is reached through; their internals through `InternalsVisibleTo`.

## Rules

1. Build the gateway as a host does, through `AddKungFoodModels` and a provider's `AddKungFood...` with settings overridden (`GatewayHost`). A stand-in `IChatClient` (`ScriptedChatClient`) takes the place of a provider's client.
2. The OpenAI-compatible adapter is proven over HTTP against `StandInChatCompletions` (in `KungFood.StandIns`, shared with the integration tier), a loopback Kestrel server that speaks the chat-completions shape: the JSON-schema request, the base address, the model id and the key.
3. A test never reaches an address outside the machine, and never gives a real key.

## Where things go

`AskingTheGateway.cs` (answers, non-conforming, unavailable, routing, price), `OpenAICompatibleOverHttp.cs`, `AskingForTheImportJobs.cs` (the two typed answers of an import and their routes), `AskingForPantryPhotos.cs` (the photos sent and the typed answer of the pantry photo job, and its route), `ProviderRegistration.cs` (what each provider registers, and when), `ReadingPicturesWithEachProvider.cs` (the request each provider's client sends for a PDF and a photo, seen on a loopback stand-in server, `StandInModelApi` for Anthropic and Bedrock, `StandInChatCompletions` for OpenAI; no real call).

A household's own key is tested in `AskingWithAHouseholdsKey.cs` and `RefusingAHouseholdsKey.cs`. `HouseholdGatewayHost` registers a `RecordingHandler` as a provider's `HttpClient`, so the real host names are seen and nothing is sent; a compatible service is an https stand-in reached through the real `IPublicWeb`, never a fake of it.

## Run

```
./build.ps1 Test-Models
```
