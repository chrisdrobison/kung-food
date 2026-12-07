# 0009: Generate the web API client with Hey API

Date: 2026-12-07. Status: accepted.

## Context

[ADR 0005](0005-controllers-openapi-scalar.md) commits the OpenAPI document as `src/web/openapi.json` and says the web app generates its TypeScript client from it. The client has to send the CSRF header `X-KF-Request: 1`, send the session cookie, and give feature code a typed refusal for an RFC 9457 problem ([problems](../problems.md)). The document is OpenAPI 3.2 and the app is on TypeScript 6.

## Decision

`@hey-api/openapi-ts`, pinned to an exact version, reads `openapi.json` and writes `src/api/generated/` (types, one function per operation named for its `operationId`, and a small fetch client). The output is committed. `npm run generate:api` regenerates it; `npm run check:api` regenerates into a temporary folder and fails when it differs from the committed files, and CI runs it in the web checks. Feature code imports only `@/api` (`src/api/index.ts`), which sets the header once, throws an `ApiProblem` (status, `type`, `title`, `detail`) for any refusal, and re-exports the generated functions and types. No request or response type is written by hand.

## Why

1. It accepts the 3.2 document and TypeScript 6, and produces a function per operation, so a response type that changes breaks the compile where the old shape was used.
2. The generated fetch client has request and error interceptors, which is where the header and the problem mapping belong.
3. Committing the output keeps the change reviewable next to the `openapi.json` diff, and the staleness check needs no network or running server.

## Costs accepted

1. The generated runtime (about 2000 lines in `src/api/generated/`) is in the repository and excluded from ESLint.
2. Hey API is pre-1.0, so an upgrade can change the output; the exact pin makes that a deliberate change with a visible diff.

## Not chosen

1. `openapi-typescript` with `openapi-fetch`: smaller and stable, but it declares a peer dependency on TypeScript 5 and the app is on 6, so `npm install` fails without overriding the peer check. It also yields paths and types rather than named functions.
2. Orval or a Kiota client: heavier output and more configuration than one fetch client needs.
3. Hand-written types over `fetch`: they drift from the API silently, which is what this decision removes.
