# 0112: CI runs only the jobs a pull request can affect

Date: 2026-12-17. Status: accepted. Built by issue 399.

## Context

`ci.yml` ran all 15 jobs on every pull request, the Docker tiers included, even when only docs, plans or the documentation site changed. Nothing requires those checks to pass (`main` has no branch protection), so a skipped job blocks nothing.

## Decision

1. **A `changes` job reads the pull request's files** with `dorny/paths-filter` and sets four outputs:
   1. `code`: any file outside `doc/`, `build/`, `.claude/`, Markdown files, `LICENSE`, and the docs and images workflows. (Added later: the images workflow is now `release.yml`.)
   2. `build`: a file in `build/`.
   3. `decisions`: a file in `doc/decisions/`, which the architecture tests check against the index.
   4. `problems`: `doc/problems.md`, which the web host tests compare with `Problems.cs`.
   (Added later: see [ADR 0117](0117-configuration-reference-generated-from-settings-classes.md) for a fifth, `config`.)
2. **Every other job needs `changes`** and runs when `code` is true, or for these three when one more output is true: Build on `build`, Architecture tests on `decisions`, Web host tests on `problems`.
3. **A change to `build/build.cs` runs only the Build job.** Every job compiles the build script, so a broken script fails whatever runs; an edit to one tier's target is not run until a pull request touches that tier, or `main`.
4. **A push to `main` runs every job**, so what scoping skipped on a pull request is caught at the merge. (Added later: see [ADR 0197](0197-landing-page-is-plain-html.md) for the landing page.)
5. **A change to `ci.yml` itself is code** and runs every job.

## Consequences

1. A docs-only pull request runs only the few seconds of the Changes job in `ci.yml`, and `docs.yml`.
2. A new CI job copies the `needs` and `if` lines; a test it relies on that reads a file outside `code` adds an output for that file, as `decisions` and `problems` do.
3. A slice README or other Markdown change runs nothing; no test reads one.
