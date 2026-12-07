# KungFood.AppHost

The Aspire app host. It starts the whole system: Postgres (`pgvector/pgvector`, tag `pg18`), an S3 emulator (`floci/floci`), the Migrator, the API and the Vite dev server for the web app. Start the system through it, never by hand ([hard rule 7](../../CLAUDE.md#hard-rules)).

## References

No project reference (`DependencyRules`). It adds projects by path, for example `AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")`.

## Rules

1. Any new dependency of the system is declared here.
2. The API starts only after the Migrator has finished and the bucket exists.
3. Tests that need infrastructure start this same host through `Aspire.Hosting.Testing` (`RunningSystem` in `KungFood.Integration.Tests`, `SystemUnderTest` in `KungFood.Acceptance`).

## Where things go

`Program.cs` declares the resources. `s3/create-buckets.sh` creates the `blobs` bucket in the emulator.

## Run and test

```
dotnet run --project src/KungFood.AppHost
dotnet test --project tests/KungFood.Integration.Tests
```

Both need Docker.
