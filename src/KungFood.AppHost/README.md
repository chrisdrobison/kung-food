# KungFood.AppHost

The Aspire app host. It starts the whole system: Postgres (`pgvector/pgvector`, tag `pg18`), pgweb (a SQL page for the database: the `Manage (pgweb)` link on the `postgres` resource in the dashboard; it signs in as the server's own role, not the API's restricted one), an S3 emulator (`floci/floci`), a Cloud Storage emulator (`floci/floci-gcp`, only for the integration tier's blob contracts; the API stays on S3), Mailpit (`axllent/mailpit`, which catches the email the API sends: its inbox is the `Inbox` link on the `mailpit` resource in the dashboard and its REST API is the same address under `/api/v1`), the Migrator, the API, the Vite dev server for the web app and, started by hand from the dashboard, [`sample-data`](../../tools/sample-data/README.md), which fills the system with sample households. Start the system through it, never by hand ([hard rule 7](../../CLAUDE.md#hard-rules)).

## References

No project reference (`DependencyRules`). It adds projects by path, for example `AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")`.

## Rules

1. Any new dependency of the system is declared here. Google sign-in's `google-client-id` and `google-client-secret` parameters are declared only when `Parameters:google-client-id` is set, so a system without them starts; see [Setting up Google sign-in](../KungFood.Web/README.md#setting-up-google-sign-in).
2. The API starts only after the Migrator has finished, the bucket exists and Mailpit is ready.
3. Tests that need infrastructure start this same host through `Aspire.Hosting.Testing` (`RunningSystem` in `KungFood.Integration.Tests`, `SystemUnderTest` in `KungFood.Acceptance`).

4. Postgres and the S3 emulator keep their data in named volumes between runs ([ADR 0008](../../doc/decisions/0008-s3-emulator-and-blob-keys.md)). A test host passes `--PersistData=false`. To start again from nothing, stop the system and remove both volumes: `docker volume ls` lists them, named `kungfood.apphost-…-postgres-data` and `kungfood.apphost-…-s3-data`.

## Where things go

`Program.cs` declares the resources. `GenerateRecipesCommand.cs` is the pop-up of `sample-data`. `s3/create-buckets.sh` creates the `blobs` bucket in the S3 emulator and `gcs/create-buckets.sh` in the Cloud Storage one.

## Run and test

```
dotnet run --project src/KungFood.AppHost
./build.ps1 Test-Integration
```

Both need Docker. `Properties/launchSettings.json` gives an IDE an `http` profile to run; the dashboard is then at `http://localhost:15170`. The API's profile in `KungFood.Web` names no address, so under the AppHost it keeps a random port.
