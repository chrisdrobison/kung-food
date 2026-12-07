# 0005: Controllers, OpenAPI and Scalar for the HTTP API

Date: 2026-12-07. Status: accepted. Decided by the owner.

## Context

The first endpoint (`/api/ping`) was a minimal API. The owner prefers controllers, so that each action's return type and attributes say what it returns. The owner also wants an OpenAPI document and Scalar as its UI, and the web app will generate its TypeScript client from that document.

## Decision

HTTP endpoints are ASP.NET Core controllers in `KungFood.Web/Controllers`. Each action returns `ActionResult<T>` and declares every status it can give with `[ProducesResponseType<T>]`. Errors are RFC 9457 problem details. `Microsoft.AspNetCore.OpenApi` produces the document at `/openapi/v1.json`, and `Scalar.AspNetCore` serves the reference at `/scalar`, both in Development only. The document is committed as `src/web/openapi.json` and a test fails when it drifts.

## Why

1. A controller action's signature and attributes list its responses in one place. A minimal API lambda returning `IResult` tells the reader and the OpenAPI generator nothing.
2. Named routes become stable operation ids, so the generated client has readable function names.
3. A committed document turns an API change into a reviewable diff, and the client generator reads a file rather than a running server.
4. Controllers, the OpenAPI package and Scalar are what the owner already runs in another project, so the conventions carry over.

## Costs accepted

1. More ceremony per endpoint than a minimal API.
2. Every API change also changes `src/web/openapi.json`, regenerated with `UPDATE_GOLDEN=1`.
3. Scalar and the document are not available in Production. Scalar's agent, MCP, telemetry and developer-tools features are switched off because they call Scalar's own service.

## Not chosen

1. Minimal APIs: rejected by the owner for the reasons above.
2. Swagger UI or Swashbuckle: not wanted; Scalar was asked for by name.
