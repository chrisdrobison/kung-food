---
title: Contributing
description: Set up Kung Food, run its checks and send a change.
---

# Contributing

Kung Food is built in small slices, each one issue and one pull request. This page gets you from a clean machine to an open pull request.

## Set up

You need:

- The [.NET 11 SDK](https://dotnet.microsoft.com/download). `global.json` names the version.
- [Node.js 26](https://nodejs.org), for the web app and this site.
- [Docker](https://www.docker.com), for Postgres and the blob store.
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell), which runs `build.ps1`.
- The [Aspire CLI](https://aspire.dev/get-started/install-cli/), only to set local secrets with `aspire secret set`.

Aspire itself comes with the solution as packages. Then, from the repository root:

```bash
./build.ps1 Run
```

This starts the whole system through the Aspire AppHost: Postgres, the blob store, the migrator, the API and the web app. The Aspire dashboard it prints links to each one. Never start the parts by hand.

## Run the checks

Every check is a target in `build/build.cs`, run through `build.ps1`. CI calls the same targets, so a check passes or fails the same way on your machine.

| Command | What it does |
|---|---|
| `./build.ps1` | Builds, runs every test tier that needs no Docker, and checks the web app. |
| `./build.ps1 Build` | Builds with no warnings allowed, and formats the C#. |
| `./build.ps1 Test-Fast` | Every test tier that needs no Docker. |
| `./build.ps1 Web-Checks` | Lint, typecheck, build and Vitest for the web app. |
| `./build.ps1 Test-Docker` | The integration and acceptance tiers. Needs Docker and no running system. |
| `./build.ps1 Docs-Build` | Builds this site. A broken link fails it. |
| `./build.ps1 All` | Everything CI runs. |
| `./build.ps1 --description` | Lists every target. |

[Testing](testing.md) explains each tier. The full command list is in [`CLAUDE.md`](https://github.com/chrisdrobison/kung-food/blob/main/CLAUDE.md#commands).

## From issue to pull request

1. **An issue.** It says what the slice does, gives Given/When/Then scenarios, and says what is left out.
2. **A branch from `main`**, named `<issue>-<slug>`, never from another open pull request.
3. **A failing test first**, in the one tier where that behaviour belongs. Then the code that makes it pass.
4. **Docs in their one home.** The roadmap says what is now built. A new choice gets a decision record. A slice rule goes in that slice's README.
5. **A pull request** that closes the issue, says what nobody has tried yet, and shows screenshots of any new screen.
6. **CI checks it.** It runs only the jobs the changed files can affect. A docs change from a branch of this repository also gets a preview of this site.

The project's own [slice guide](https://github.com/chrisdrobison/kung-food/blob/main/.claude/skills/slice/SKILL.md) has every step.

## The rules in plain words

The [hard rules](https://github.com/chrisdrobison/kung-food/blob/main/CLAUDE.md#hard-rules) are the exact text. In short:

**Shape**

- Dependencies point inward. The domain knows nothing of databases, HTTP or models.
- Controllers and MCP tools hold no logic. They send a message on the bus and map the answer.
- One handler class per slice, one `Handle` method per message. One type per C# file.
- Ports are interfaces in Repositories. Each kind of outside system gets its own data source library.

**Data**

- Every command and query is scoped to a household.
- Stored amounts are exact. Rounding happens only on screen.
- AI output is saved only as a proposal a person accepts. AI never does quantity arithmetic.
- The C# Kitchen engine is the authority for quantity maths. Change the shared fixtures first.

**Tests**

- Test behaviour, not code, and each behaviour once.
- No fakes of our own repositories. Use cases run on real Postgres.

**Edges and tooling**

- Every HTTP action declares its responses, and the OpenAPI file changes in the same pull request.
- Access checks are named authorization policies, never hand-written in an action.
- The web app's features use the project's UI wrappers, never Nuxt UI directly.
- Aspire starts everything, tests included. A new dependency is declared in the AppHost.
- A check is a build target. CI never runs `dotnet test` or `npm run` directly.

**Docs**

- Each kind of fact has one home: what is built in the roadmap, why in a decision record, a term in the glossary.

## License

Kung Food is free software under the [GNU Affero General Public License v3.0](https://github.com/chrisdrobison/kung-food/blob/main/LICENSE).

You may use, change and self-host it. If you run a changed version as a service for others, the license requires you to offer them your source.
