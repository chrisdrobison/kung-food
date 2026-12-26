# 0199: A household's own key answers its AI jobs, with no fallback

Date: 2026-12-26. Status: accepted. Built by issue 605, the second slice of epic 600.

## Context

[ADR 0198](0198-household-model-keys-sealed-in-the-data-source.md) keeps a household's model key and nothing used it. Using it means choosing what happens when it fails, which model it asks, and how the server may safely call an address a household typed.

## Decision

1. **No fallback.** A household with a key is asked with that key only. When it is refused, out of credit, cannot be opened, names a model or address the provider does not know, or leads to an address that is not public, the job says so (`household-model-key-not-usable`, or an import's own failure). The server's key is not used.
2. **The household names the model** for `OpenAI` and `OpenAICompatible`; such a call has no known price and is recorded with a cost of $0. `Anthropic` and `Bedrock` use the built-in routes and prices only, never the operator's `Models:Routing`. It works on a server with no provider of its own.
3. **One client per call, built by a factory** each provider library registers, keyed by the provider, beside one that names why a call failed. Each provider has one shared `HttpClient`. The key goes on the client or the request, never on that shared client. Base addresses are named, so the server's environment cannot redirect a household's call. The Anthropic SDK still adds `ANTHROPIC_CUSTOM_HEADERS`, so a household's request is cut down to the headers it needs.
4. **Bedrock sends a bearer token only if told to**: with `AWSTokenProvider` set and no `AuthSchemePreference` of `httpBearerAuth`, the AWS SDK sends no key. It is also given anonymous credentials and `IgnoreConfiguredEndpointUrls`, and FIPS and dual-stack are set off, which the SDK otherwise reads from the server's AWS settings.
5. **A household's address is reached only through `IPublicWeb`** (the page fetcher's data source): every address the host resolves to is public when the key is saved and again when each connection opens, redirects are not followed, and an answer over 5 MiB is stopped. As for the page fetcher, tests may reach loopback, with a certificate that does not validate, only in Development ([ADR 0148](0148-loopback-for-tests-is-not-a-setting.md)).
6. **Everything kept is always sealed**, with an empty key for a service that has none, so an edit of its address or model is noticed. The model is part of the associated data only when there is one, so keys saved before it still open.
7. **A failed household call logs the exception's type, never its message**, and an answer that does not fit its schema is not quoted: a service can repeat the key in what it sends back.

## Consequences

1. The budget rule is unchanged until slice 3: a household's own calls are held to its budget and the server-wide ceiling, and an Anthropic or Bedrock call counts towards both at the built-in price.
2. A key saved before the model was kept for OpenAI, or for an OpenAI-compatible service, reads as needing saving again.
3. A household cannot use a model service on the server's own network.
