# KungFood.PageFetcher.Tests

Tests of the page fetcher's guards ([ADR 0020](../../doc/decisions/0020-guarded-page-fetch.md)). A small Kestrel server on a loopback port plays the site, so the tests need no Docker and no outside network.

## References

`KungFood.DataSources.PageFetcher`, whose internals it sees through `InternalsVisibleTo`.

## Rules

1. Build the fetcher the way a host does, through `AddKungFoodPageFetcher` with settings overridden (`FetcherHost`). A test that serves a page from `LocalSite` registers `LoopbackAccess` allowed, the only test that may; the tests of refusal turn it off and prove loopback is refused without it.
2. Address classification and robots.txt rules are pure and tested directly (`ClassifyingAddresses`, `ReadingRobotsRules`). Everything else goes through `IPageFetcher.FetchAsync`.
3. A test never reaches an address outside the machine. A blocked address is refused before a connection, so the tests of private and metadata addresses open no socket.

## Where things go

One file per behaviour: `FetchingAPage.cs` (good pages, redirects, content type, size, time, status), `RefusingBlockedAddresses.cs`, `HonouringRobots.cs`. `FetchingAClientMetadataDocument.cs` covers the OAuth client metadata source (`ClientMetadataHost.cs` builds it, `ManualTime.cs` moves its cache clock). `LocalSite.cs` is the server and `FetcherHost.cs` builds the fetcher.

## Run

```
./build.ps1 Test-PageFetcher
```
