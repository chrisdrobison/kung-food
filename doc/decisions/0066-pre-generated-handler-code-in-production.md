# 0066: Production starts from pre-generated handler code

Date: 2026-12-13. Status: accepted. Built by issue 260.

## Context

Wolverine turns each handler into generated code. Up to 6.x it compiled that code with Roslyn on the first message, in every environment. Wolverine 7 starts Production in `Static` mode instead: nothing is compiled at run time, the types must already be in the application assembly, and a host that cannot find one fails to start (`MissingPreBuiltTypesException`).

Our handlers are in `KungFood.Interactors`, which `Discovery.IncludeAssembly` finds, but the host is `KungFood.Web`. `AddWolverine` is called from Interactors, so Wolverine took Interactors as the application assembly; `codegen write` writes into the entry project, and Static mode read from Interactors. With that mismatch Wolverine did not fail; it fell back to scanning assemblies and found no types.

## Decision

1. **Production is `Static`.** We keep Wolverine's 7 default and set nothing for it. Development and every test host stay `Dynamic`.
2. **The generated code is built, not committed.** `./build.ps1 Generate-Code` builds `KungFood.Web`, runs `codegen write` and leaves the source in `src/KungFood.Web/Internal/Generated` (git-ignored). The command builds the host and writes files; it starts no service and reaches no database.
3. **Only a publish and the Integration tier compile it in.** `KungFood.Web.csproj` removes `Internal/Generated` from the build unless `PregeneratedWolverine` is `true`, so a stale file never breaks a normal build or a test. `./build.ps1 Publish-Web` runs `Generate-Code`, then publishes to `artifacts/web` with that property set. A plain `dotnet publish` fails with a message pointing at the target.
4. **`Program.cs` names the application assembly.** It sets `ApplicationAssembly` to the Web assembly in the callback it passes to `AddKungFoodInteractors`, so `codegen write` and Static mode agree. `Discovery.IncludeAssembly` still finds the handlers.
5. **`Program.cs` ends with `RunJasperFxCommands(args)`**, which is how `codegen write` is reached. The in-process web tests set `JasperFxEnvironment.AutoStartHost`.
6. **A test starts the API in Production.** `ProductionStart` in the Integration tier starts the AppHost with the API's `ASPNETCORE_ENVIRONMENT` set to `Production`, waits for `/health` and checks the OpenAPI document is not served, which only Production does. `Test-Integration` runs `Generate-Code` first and builds with the property set, so the API the AppHost starts has the code. A missing type fails the API's start and the test.

## Consequences

1. A self-hosted install runs what `Publish-Web` produced. A change to a handler, a message or a policy needs a new publish; Wolverine cannot see that generated code is out of date, and `Generate-Code` deletes it first.
2. The first command in a Production process no longer pays the Roslyn compile (about 3.5 seconds, [ADR 0001](0001-wolverine-for-messaging.md)).
3. `WolverineFx.RuntimeCompilation` stays referenced: Development and the tests need it.
4. `Test-Integration` takes one more build and one more system start (about a minute).
5. Generated code compiles with `AlwaysUseServiceLocationFor` and under warnings as errors.
