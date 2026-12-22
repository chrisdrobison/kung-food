# 0020: A page is fetched only through guards, and only the fetcher decides what it may reach

Date: 2026-12-08. Status: accepted.

## Context

An import starts from a URL a member typed, and the server fetches it. That is server-side request forgery waiting to happen: the address can name the server's own loopback, the machine's neighbours on a private network, or the cloud metadata service (`169.254.169.254`), whose answer holds credentials. It can also name a public host that redirects to one of those, or a name whose DNS answer changes between a check and the connection (DNS rebinding). A page can be huge, endless, compressed to a fraction of its size, slow, or not a page. A site can ask not to be fetched.

## Decision

1. **The fetcher is a port and an adapter.** `IPageFetcher` (`KungFood.Repositories`) takes a URL and returns the page or a typed `ImportFailure`. The adapter, `GuardedPageFetcher` in `KungFood.DataSources.PageFetcher`, holds every guard below. Nothing above it checks an address: a use case cannot forget a guard it does not own. The use case stores the bytes in the household's blob store and the facts (final URL, fetch time, SHA-256, type, size) with the import.
2. **The address is checked where the socket connects.** A `SocketsHttpHandler.ConnectCallback` resolves the name, refuses the whole connection if any resolved address is not public, and connects to an address it has just checked. A name that resolves to a private address, or to a different address the second time, never gets a socket. The classification (`AddressPolicy`) is a pure function. It refuses loopback, private (10/8, 172.16/12, 192.168/16), link-local (169.254/16, fe80::/10, which holds the metadata address), carrier-grade NAT (100.64/10), unique-local IPv6 (fc00::/7), unspecified, multicast, reserved and documentation ranges, and anything not in IPv6 global unicast. The IPv4 inside an IPv6 form (mapped, NAT64, 6to4) is classified as that IPv4 address. An address written as an IP in the URL is refused before any connection as well.
3. **Redirects are followed by hand**, at most five, and each hop is checked again for scheme, user-info, port and address. Automatic redirects are off.
4. **Only `http` and `https` on their default ports (80, 443), with no user-info.** A page on port 6379 is not a recipe.
5. **Limits.** One time limit (20 s) covers robots.txt, every redirect and the body. The body is read in chunks and counted as it arrives, after decompression, up to 5 MB, so a missing or false `Content-Length` and a small download that inflates are both caught. The content type must be `text/html` or `application/xhtml+xml`, checked before the body is read. All are `PageFetcherOptions` with safe defaults.
6. **robots.txt is honoured** for the product token `KungFoodImporter` and for `*`, with the longest matching rule winning and allow winning a tie. It is read again for each host a redirect reaches. A missing, unreadable, slow or 5xx robots file allows the fetch (RFC 9309 would disallow on a 5xx; a flaky robots file should not make a site unimportable). A robots file read from a blocked address fails the import like any blocked address.
7. **No ambient identity.** No cookies, no credentials, no proxy from the environment, a fixed `User-Agent` of `KungFoodImporter/1.0` with no contact details.
8. **A test-only loopback option.** `PageFetcher:AllowLoopbackForTests` lets a loopback address be fetched, on any port, so tests can serve a page from a local server. It defaults to off, the AppHost project never sets it, and nothing but test code may. Two places set it, both test fixtures: `FetcherHost` in the page fetcher tests, and `RunningSystem` in the integration tests, which adds it as an environment variable to the `api` resource of the AppHost it builds through `Aspire.Hosting.Testing`, so a test can have the real API fetch a saved page from a stand-in site on loopback (`StandInRecipeSite`). That system therefore refuses nothing on loopback; a test of the refusal of non-public addresses there uses a link-local one, and the loopback refusal is proven in the page fetcher tests with the option off. With it on, the fetcher can reach services on its own machine, so it must never be set on a running system. A test proves loopback is refused when it is off.
9. **The reason is a type, the sentence is made at the edge.** `ImportFailure` is `BlockedAddress`, `NotAllowedByRobots`, `TooLarge`, `NotAWebPage`, `TimedOut`, `Unreachable` (also too many redirects) or `BadStatus`. The API gives the code and a readable sentence. A failure stores nothing in the blob store.

## Not done, on purpose

1. **No evasion of bot protection or paywalls.** A site that blocks the server is handled by the member's own browser later ([import plan](../plans/03-import.md)), never by pretending to be one.
2. **No headless browser tier yet.** A page that needs JavaScript to show a recipe fails to give one, later, in extraction. The Playwright tier in the plan is a separate decision; it would need the same address guards on every request the browser makes.
3. **No allow-list of sites and no per-household rate limit.** A member can ask the server to fetch any public page. Rate limiting belongs with batch import.
4. **No cache of robots.txt between imports.** Each import reads it again.

## Costs accepted

1. A site on a non-standard port cannot be imported.
2. A host with both a public and a private address (split-horizon DNS) is refused whole.
3. One extra request per import and per redirect hop for robots.txt.
4. An import fetches from the machine's own network position. A network where the server can reach private ranges is still protected by the check, but the check is the only defence there; egress rules on the host are worth adding when the system is deployed.

Added later: see [ADR 0100](0100-importing-the-page-open-in-the-browser.md) for a page the member's browser hands over, which the server does not fetch.

Added later: see [ADR 0162](0162-an-import-ignores-robots-txt.md), which replaces decision 6. robots.txt is no longer read.

Added later: see [ADR 0164](0164-youtube-videos-are-read-with-yt-dlp.md), which is the one exception to "no evasion of bot protection": a YouTube video is read with yt-dlp.
