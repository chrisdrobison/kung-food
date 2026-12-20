# Kung Food

A household recipe system: import recipes from anywhere, edit them as structured data, scale them into measures that make sense, plan the week with what is already in the house, and drive it all from your own Claude or ChatGPT.

> [!WARNING]
> Kung Food is under active development. Features, the API and the database schema still change without notice, and there is no stable release yet. The [roadmap](doc/plans/08-roadmap.md) says what is built and what is not.

## Quick start

### Install

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (`global.json` names the version)
- [Node.js 26](https://nodejs.org)
- [Docker](https://www.docker.com), running
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell), which runs `build.ps1`
- [Aspire CLI](https://aspire.dev/get-started/install-cli/), only to set local secrets

Aspire itself comes with the solution as packages.

### Run

From the repository root:

```bash
./build.ps1 Run
```

This starts Postgres, the blob store, the migrator, the API and the web app through the Aspire AppHost. Open the Aspire dashboard link it prints, then the `web` link, and create an account. The first account becomes the instance admin.

Built-in AI features need a model provider. By default the local system uses Amazon Bedrock with your machine's AWS credentials. To use an Anthropic key instead:

```bash
aspire secret set Models:Provider Anthropic --apphost src/KungFood.AppHost
aspire secret set Parameters:models-anthropic-api-key <key> --apphost src/KungFood.AppHost
```

The [configuration reference](https://kungfood.dev/docs/configuration/reference#local-development-the-apphost) lists the other providers and every local setting.

## More

- [Documentation](https://kungfood.dev): what Kung Food does, self-hosting, connecting an assistant
- [Contributing](https://kungfood.dev/docs/contributing): checks, tests and how to send a change

## License

Kung Food is free software, licensed under the [GNU Affero General Public License v3.0](LICENSE). You may use, change and self-host it. If you run a changed version as a service for others, the license requires you to offer them your source.
