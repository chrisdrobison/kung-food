# KungFood.DataSources.PageFetcher

The page fetcher behind `IPageFetcher`: it fetches the web page of an import and refuses everything it should not reach. The threat and the guards are in [ADR 0020](../../../doc/decisions/0020-guarded-page-fetch.md).

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `GuardedPageFetcher` implements `IPageFetcher`. It is `internal sealed`, registered by `AddKungFoodPageFetcher`, and it returns a typed `ImportFailure` for every page it cannot get; it throws only for the caller's own cancellation.
2. The address is checked on the IP the socket connects to (`ConnectCallback` and `AddressPolicy`), never only on the URL. Redirects are followed by hand, at most five, and every hop is checked again. Only `http` and `https` on their default ports, with no user-info.
3. One time limit covers redirects and body. The body is counted while it is read, after decompression. The content type must be HTML for a page. A page's picture goes through the same guards by `FetchImageAsync` (ADR 0034): the content type may be `image/*`, `application/octet-stream`, `binary/octet-stream` or missing (the picture is judged by its bytes later), the body is capped at `PageFetcher:ImageMaxBytes` (15 MiB) while it is read and the whole fetch at `PageFetcher:ImageTimeout` (20 s). A wrong type or an over-size body is a typed failure, never an exception.
4. robots.txt is not read: a member asks for each page ([ADR 0162](../../../doc/decisions/0162-an-import-ignores-robots-txt.md)).
5. No cookies, credentials or proxy. The `User-Agent` carries a product name and no contact details.
6. Loopback is refused unless a test fixture allows it through `LoopbackAccess`. It is not a setting and is never bound from configuration: this library's tests register it, and the systems the integration and acceptance tests start as processes get it from the environment variables `KUNGFOOD_TEST_ALLOW_LOOPBACK` and `KUNGFOOD_TEST_CLIENT_METADATA_ORIGIN`. They are read only in the Development environment; Production ignores them ([ADR 0148](../../../doc/decisions/0148-loopback-for-tests-is-not-a-setting.md)).

7. `GuardedClientMetadataSource` implements `IClientMetadataSource` for the OAuth server ([ADR 0080](../../../doc/decisions/0080-oauth-authorization-server.md)). It shares the connect guard (`PublicAddressConnector`) but follows no redirect, accepts only a 200 JSON answer of at most 5 KB, fetches only a `client_id` the Domain's `ClientIdUrl` allows, and caches a good document as its headers say up to 24 hours and never an error. With `LoopbackAccess` allowed, a test origin answers every allowed host from a local server.

8. `PublicWeb` implements `IPublicWeb` for an address a household chose ([ADR 0199](../../../doc/decisions/0199-asking-with-a-households-own-key.md)). It shares `PublicAddressConnector`, so saving and connecting check the same way; its handler follows no redirect, decompresses nothing and stops an answer over 5 MiB (`SizeLimitedAnswerHandler`). With `LoopbackAccess` allowed it accepts a loopback host's certificate that does not validate.

## Settings

The `PageFetcher` section, bound to `PageFetcherOptions`: `MaxBytes` (5 MiB), `Timeout` (20 s), `MaxRedirects` (5), `UserAgent` (`KungFoodImporter/1.0`). The `ClientMetadata` section (`ClientMetadataOptions`): `ExtraHosts`, `Timeout` (5 s), `MaxCache` (24 h), `DefaultCache` (5 min).

## Where things go

`GuardedPageFetcher.cs` is the adapter, `AddressPolicy.cs` the address classification (a pure function), `PageFetcherOptions.cs` the settings, `PageFetcherServices.cs` the registration. `PageFetchException.cs` and `BlockedAddressException.cs` are internal and never leave the adapter.

## Tests

`tests/KungFood.PageFetcher.Tests`, against a server on a loopback port. No Docker, no outside network.

```
./build.ps1 Test-PageFetcher
```
