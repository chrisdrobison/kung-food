# 0016: Integration and acceptance tests start the AppHost through Aspire.Hosting.Testing

Date: 2026-12-07. Status: accepted. The Phase 0 check passed on 2026-12-07 (see Check results). The architecture plan stated this as a ground rule from the start; it had no ADR, and the Phase 0 check (issue 2) asked for its outcome to be recorded in one.

## Context

Tests that need Postgres, the blob store, the migrator, the API or the web app must run against the topology developers run, or the two drift apart. Two ways were open: a second, test-only wiring (raw containers or a compose file), or the AppHost itself, started from the test.

## Decision

1. The integration and acceptance tiers start the AppHost with `DistributedApplicationTestingBuilder.CreateAsync<Program>` from `Aspire.Hosting.Testing`, wait for the `api` resource to be healthy and the `web` resource to be running, and use it. No test starts a container by hand ([hard rule 7](../../CLAUDE.md#hard-rules)).
2. One AppHost per test session. Integration shares `RunningSystem` with `[ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]`; acceptance starts `SystemUnderTest` once in a Reqnroll `[BeforeTestRun]` hook. A test asserts that integration started exactly once.
3. Tests that need no infrastructure do not start it. Specs reference no data source, EF Core, Npgsql or Aspire, and an architecture rule enforces that.
4. Outside services are stand-ins that the test process hosts and the AppHost is pointed at (`StandInGoogle`), set through command-line arguments to the builder.
5. `Aspire.Hosting.Testing` is pinned in `Directory.Packages.props` with the other Aspire packages (17.0.1 on this date). Aspire ships breaking majors often, so an upgrade is deliberate.

## Costs accepted

1. Docker must be running, for the integration tier and the acceptance tier. Specs, Kitchen, Imaging, Web host and Architecture tests do not need it.
2. Start-up of about 12.6 seconds once per session on the machine below, and about 13 to 17 seconds of teardown after the last test. Both are in the numbers below.
3. The `web` resource runs `npm`, so the web packages must be installed first.

## Check results

Run on 2026-12-07. Outcome: **pass**. One AppHost starts for the session, reaches a healthy `api` and a running `web`, serves the integration and acceptance tests, and does the same in CI. The documented fallback was none (the plan only says we do not keep a second wiring), so none was adopted.

Local: Apple M1 Max, 10 cores (8 performance, 2 efficiency), Docker 29.10.1 with 10 CPUs available, images already pulled, Debug build, `--no-build`. Each tier run three times in a row.

| What | Integration (117 tests) | Acceptance (4 scenarios) |
|---|---|---|
| Start-up to a ready system | median 12.57 s, range 12.55 to 12.66 s | median 12.53 s, range 12.34 to 13.02 s |
| Tests, first test start to last test end | 17.7 s in all three runs | median 5.3 s, range 5.0 to 5.4 s |
| Teardown, last test end to end of session | median 15.3 s, range 13.4 to 15.3 s | median 16.5 s, range 16.4 to 16.6 s |
| Whole `dotnet test` | median 47.0 s, range 45.2 to 47.2 s | median 36.8 s, range 35.9 to 38.8 s |

How these were taken. Start-up is a stopwatch around the existing start-up code (create the builder, build, start, wait for `api` healthy and `web` running) in `RunningSystem` and `SystemUnderTest`, written to a file by one temporary line in each that was removed again; no committed code changed. The phase split is from the TRX report (`--report-trx`): session start to the first test's start, first test start to last test end, last test end to session end. For integration the first-test figure (12.6 to 12.7 s) matches the stopwatch. For acceptance it is 12.8, 13.5 and 15.4 s, longer than the stopwatch because it also covers starting Playwright and launching Chromium. Start-up is about 28 percent of an integration session and about 35 percent of an acceptance session.

CI: GitHub-hosted `ubuntu-latest`, x64, Release build, read-only from `gh run view <id> --json jobs` and `--log`. Core count and image pre-installation on the runners were not checked. A runner starts each job fresh, so these figures include whatever images the AppHost pulls.

| What | Integration, 12 runs (47882802001 to 47938188736) | Acceptance, 4 runs (47929472144 to 47938188736) |
|---|---|---|
| Job total | median 130 s, range 110 to 157 s | median 152 s, range 124 to 174 s |
| `dotnet test` step | median 101 s, range 89 to 129 s | median 63.5 s, range 60 to 73 s |
| Test run as TUnit reports it (build excluded) | median 73.7 s, range 65.6 to 80.3 s | median 62.1 s, range 58.4 to 71.7 s |
| Chromium install step | not used | median 52.5 s, range 37 to 70 s |

The integration step is the build (21 to 49 s, median 28.6 s) plus the test run. The acceptance project is built in the Chromium install step, which is why its test step is close to its test run. Acceptance has only four runs on `main` because the job was added in pull request 106. The integration runs span a growing suite (89 to 117 tests), so their range is wider than one suite would give.

CI start-up on its own was not obtained: the logs carry no per-test times, and the TRX report is uploaded only when a job fails. The test run is about 1.6 times longer in CI than locally for integration (median 73.7 s against 46.3 s, both as TUnit reports the run) and about 1.7 times for acceptance (62.1 s against 36.1 s, likewise). Whether start-up, the tests or teardown account for the difference is not known.

Not measured: a cold start with no images pulled on the laptop; start-up under a loaded machine or with parallel test sessions; time per resource inside the AppHost; whether CI start-up is dominated by image pulls.

## Fallback

None was written down. If a later Aspire major breaks `Aspire.Hosting.Testing`, stay on the pinned version until a deliberate upgrade works.
