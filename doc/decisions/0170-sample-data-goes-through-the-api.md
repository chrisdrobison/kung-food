# 0170: Sample data goes through the public API

Date: 2026-12-23. Status: accepted.

## Context

A new system is empty, so looking at a feature means typing its data first. The owner asked for a way to fill the app with sample data from Aspire.

## Decision

1. **A console program**, `tools/sample-data`, which the AppHost declares as `sample-data` and starts only when asked.
2. **Only the public HTTP API**, signed in with a password. No database access, no new endpoint and no model call. It references Contracts alone.
3. **It adds only what is missing**, so it can be run again.
4. **Dates are relative to the day of the run.**
5. **Loopback only.** The password is in the repository, so it refuses any other address.

## Why

1. Data that passes the API's own rules cannot be a state the app cannot make, and search, photos, weights and notices are built as they are for a person.
2. A change of a shape breaks the build instead of the run.
3. A week planned last month is history, not a plan.

## Costs accepted

1. It is slower than writing rows, and what only an import or a model makes (provenance, proposals) is not there.
2. A week it planned partly before stopping is not completed.
3. It cannot record when something was added, so every recipe is new today.

## Not built

A button in the app, data for a hosted system, and removing the sample data: remove the volumes.
