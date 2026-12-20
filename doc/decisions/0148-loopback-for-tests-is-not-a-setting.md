# 0148: Loopback for tests is not a setting

Date: 2026-12-20. Status: accepted.

## Context

[ADR 0020](0020-guarded-page-fetch.md) item 8 made loopback fetching a setting, `PageFetcher:AllowLoopbackForTests`, and the OAuth client-metadata source added `ClientMetadata:LoopbackOriginForTests`. No deployment sets them, yet the generated configuration reference listed them, and a settings class is bound from any source a deployer can reach.

## Decision

1. **Neither is a setting.** `PageFetcherOptions` and `ClientMetadataOptions` no longer have the properties, so they are not bound from configuration and not documented.
2. **`LoopbackAccess`, an internal record, carries them.** `AddKungFoodPageFetcher` registers it with `TryAddSingleton`, read from the environment variables `KUNGFOOD_TEST_ALLOW_LOOPBACK` and `KUNGFOOD_TEST_CLIENT_METADATA_ORIGIN` only when the host environment is Development, as the AppHost sets it. In any other environment, Production included, both are off whatever the variables say.
3. **This library's tests register `LoopbackAccess` directly** (internals are visible to them), so a test that proves loopback is refused has it off by construction. The integration and acceptance tests start the API as a separate process, which no registration reaches, so their fixtures add the two environment variables to the `api` resource.
4. `Google:Authority`, `GoogleDrive:ApiBase` and `OpenFoodFacts:BaseUrl` stay settings. They name an endpoint and are checked to be https (http only on loopback); they are not a guard, and a mirror or proxy is a real deployment.

## Consequences

1. The configuration reference no longer lists the two.
2. A deployed image runs as Production, where the variables are ignored, so the guard cannot be weakened by configuration at all. Running the API as Development with the variables set still weakens it; that is a developer's machine.
