# KungFood.Web

The API host and the composition root. It serves the HTTP API, the OpenAPI document and Scalar (Development only), and in production the built web app. A controller maps a request to a message, sends it through the Wolverine bus and maps the result back.

## References

`Application`, `Interactors`, `Contracts`, `ServiceDefaults` and the two data sources (`DependencyRules`). Not `Repositories` (`The_web_project_has_no_project_reference_to_Repositories`).

## Rules

1. HTTP endpoints are controllers: sealed, `ControllerBase`, `[ApiController]`, no minimal APIs. Every action declares its responses and names a policy or `[AllowAnonymous]` (`TransportRules`, hard rules [15](../../CLAUDE.md#hard-rules) and 16).
2. An action in a household route carries the `HouseholdMember` policy, and no controller resolves the `Caller` itself. The one action by someone who is not yet a member, accepting an invitation, carries `SignedIn` (`TransportRules`, [ADR 0007](../../doc/decisions/0007-household-scoping.md)).
3. Only `Program.cs` names a data source, and nothing here names EF Core or Npgsql (`IdentityBoundaryRules`, `TransportRules`).
4. ASP.NET Core Identity stays in `Auth/` ([ADR 0006](../../doc/decisions/0006-identity-stays-in-the-transport.md)).
5. Each refusal from `KungFood.Application` becomes a problem listed in [doc/problems.md](../../doc/problems.md) (`ProblemRules`).
6. The committed OpenAPI document `src/web/openapi.json` matches what this project serves (`OpenApiContract`).

## Where things go

`Controllers/EatersController.cs` and `Controllers/InvitationsController.cs` for endpoints, `Auth/` for sign-in and policies, `EaterMapping.cs` for Domain to Contracts mapping. `Program.cs` wires everything.

## Tests

```
dotnet test --project tests/KungFood.Web.Tests
dotnet test --project tests/KungFood.Architecture.Tests
```
