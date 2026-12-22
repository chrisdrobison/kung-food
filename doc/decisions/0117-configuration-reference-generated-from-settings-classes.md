# 0117: The configuration reference is generated from settings classes

Date: 2026-12-18. Status: accepted. Built by issue 414.

## Context

Self-hosters run the published images ([ADR 0107](0107-container-images.md)) and need every setting the API and the migrator read. Some settings were classes bound from a section (`PageFetcherOptions`, `ModelsOptions` and others); others were read by key where they were used (`Passkeys:*`, `OAuth:KeySecret`, `DataProtection:KeySecret`, `Google:*`, `AppRole:Password`, the connection string). A hand-written list would go stale the first time a setting changed ([ADR 0111](0111-documentation-site.md): facts that change with the code are generated).

## Decision

1. **Every setting we read is a property of a settings class**: a class with a `const string Section`, one per file, in the project that reads it, bound from that section. A key we read by name is a mistake. The Web host's classes are `PasskeysOptions`, `GoogleSignInOptions`, `OAuthKeyOptions` and `DataProtectionKeyOptions`; the connection string is `PostgresConnectionOptions` (its key set with `[ConfigurationKeyName]`) and the migrator's role password `AppRoleOptions`, both in the Postgres data source, which the migrator already uses.
2. **The class says what the page says.** The summary is the property's XML documentation, so the data sources that hold settings generate a documentation file, with CS1591 suppressed. A secret carries `[PasswordPropertyText]`, a setting the host will not start without `[Required]`, and a minimum length `[MinLength]` with the same constant the start-up check uses. These are framework attributes, so no project gains a reference. They describe only: the existing start-up checks still enforce, and nothing validates options with data annotations.
3. **`ConfigurationDocument` in the Web host tests renders the page** (`doc/site/docs/configuration/reference.md`) from every type with a `Section` constant in the Web assembly and the `KungFood.*` assemblies it references, and fails when the committed page differs or a setting has no summary. `UPDATE_CONFIG=1`, run by `./build.ps1 Generate-Config`, writes it, as `Generate-Problems` writes `doc/problems.md`. The Web host tests are the one fast tier that can see the API and every data source.
4. **The AppHost's parameters are read from the text of `src/KungFood.AppHost/Program.cs`**: each `AddParameter` call, whether it is secret or generated, and the variables it sets, plus the AppHost's own settings it passes on. Referencing the AppHost from the Web host tests would bring Aspire hosting into a tier without Docker and build a model that changes with the machine's settings. The test fails when it finds an `AddParameter` it cannot read, so a new shape is not left off silently. The page marks this table as the local development route.
5. **Settings the libraries read themselves are not tabled**: the AWS SDK's `AWS` section, OpenTelemetry's `OTEL_*`, ASP.NET Core's `Kestrel` and `ASPNETCORE_*`, Serilog's `Serilog`, and Aspire's `Aspire:*`. The hand-written overview names them and links to their own documentation.
6. **CI's `changes` job has a fifth output, `config`**, for the reference page; the Web host tests run on it, as on `problems` ([ADR 0112](0112-ci-runs-what-a-pull-request-can-affect.md)).

## Consequences

1. A new setting fails the Web host tests until `./build.ps1 Generate-Config` is run and the page committed.
2. A new setting needs a summary, and a secret its attribute; the attribute is the reviewer's to check, since nothing fails when it is missing.
3. Defaults on the page are the class's own. Where the code treats a blank value as unset (the Google authority), the page shows the class's default.
