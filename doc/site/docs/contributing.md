---
title: Contributing
description: Set up Kung Food, run its checks and send a change.
---

# Contributing

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (version pinned in `global.json`)
- [Node.js 26](https://nodejs.org)
- [Docker](https://www.docker.com)
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell)
- [Aspire CLI](https://aspire.dev/get-started/install-cli/)

Start the system from the repository root:

```bash
./build.ps1 Run
```

The Aspire AppHost starts Postgres, the blob store, the migrator, the API and the web app, and prints a link to the Aspire dashboard.

## Running checks

Every check is a target in `build/build.cs`, run through `build.ps1`. CI runs the same targets.

| Command | Runs |
|---|---|
| `./build.ps1` | Build, every test tier that doesn't need Docker, web app checks |
| `./build.ps1 Build` | Build with warnings as errors; formats C# with CSharpier |
| `./build.ps1 Test-Fast` | Every test tier that doesn't need Docker |
| `./build.ps1 Web-Checks` | Lint, typecheck, build and Vitest for the web app |
| `./build.ps1 Test-Docker` | Integration and acceptance tiers (Docker required; stop any running AppHost first) |
| `./build.ps1 Docs-Build` | This site; fails on broken links |
| `./build.ps1 All` | Everything CI runs |
| `./build.ps1 --description` | List every target |

See [Testing](testing.md) for the tiers.

## Workflow

Each slice is one issue and one pull request.

1. Open or pick an issue with Given/When/Then scenarios and an explicit out-of-scope list.
2. Branch from `main` as `<issue>-<slug>`.
3. Write a failing test in the tier that owns the behaviour, then make it pass.
4. Update the roadmap, and add a decision record or slice README rule if the change calls for one.
5. Open a pull request that closes the issue. Include screenshots of any new UI.

CI runs only the jobs affected by the changed files. Docs changes from a branch in this repository get a preview deployment of this site.

## Project rules

[`CLAUDE.md`](https://github.com/chrisdrobison/kung-food/blob/main/CLAUDE.md) holds the hard rules and commands for AI coding agents working in the repository, and is a useful reference for the project's conventions. The [architecture overview](https://github.com/chrisdrobison/kung-food/blob/main/doc/architecture/README.md) covers the same ground for people.

## License

Kung Food is licensed under the [GNU Affero General Public License v3.0](https://github.com/chrisdrobison/kung-food/blob/main/LICENSE). If you run a modified version as a network service, the license requires you to offer its source to that service's users.
