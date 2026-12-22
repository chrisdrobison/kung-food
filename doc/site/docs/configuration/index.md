---
title: Configuration
description: How Kung Food reads its settings, with examples.
---

# Configuration

Kung Food has two processes: the **API**, which also serves the web app, and the **migrator**, which applies database migrations and exits. Both use standard ASP.NET Core configuration. Every setting is listed in the [configuration reference](./reference.md).

## Configuration sources

In order of precedence, lowest first:

1. `appsettings.json` beside the program.
2. `appsettings.<Environment>.json`, where the environment is `ASPNETCORE_ENVIRONMENT` (`Production` when unset).
3. Environment variables.
4. Command-line arguments.

In containers, use environment variables. Keys are `:`-separated, such as `Models:Provider`; in environment variables, replace each `:` with `__`:

```bash
Models__Provider=Anthropic
```

Set list items by zero-based index:

```bash
Passkeys__Origins__0=https://recipes.example.com
```

Keep secrets such as `OAuth:KeySecret` and API keys in environment variables or a secret store, not in `appsettings.json`. The reference marks secrets and minimum lengths; the API won't start if a required setting is missing or a secret is too short.

## Third-party settings

These belong to libraries Kung Food uses and aren't in the reference:

- **AWS SDK** (S3 blob store): the `AWS` section (`AWS__Region`, or `AWS__ServiceURL` for S3-compatible stores) and standard AWS credentials such as `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY`. See the [AWS SDK for .NET configuration guide](https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/net-dg-config-netcore.html).
- **OpenTelemetry**: set `OTEL_EXPORTER_OTLP_ENDPOINT` to export telemetry. See the [exporter settings](https://opentelemetry.io/docs/specs/otel/protocol/exporter/).
- **ASP.NET Core**: `ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT` and `Kestrel`. See [Configuration in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/configuration/).
- **Serilog**: log levels. `Serilog__MinimumLevel__Default=Warning` sets the level for everything, and `Serilog__MinimumLevel__Override__Wolverine=Warning` for one source. The `Logging` section is not read. See [Serilog.Settings.Configuration](https://github.com/serilog/serilog-settings-configuration).

## Example: choose a model provider

AI features, such as recipe extraction from photos and pantry recognition, need a model provider. The default, `Models:Provider=None`, disables them; everything else works. For Anthropic:

```bash
Models__Provider=Anthropic
Models__Anthropic__ApiKey=<your Anthropic API key>
```

Other providers:

| Provider | Settings |
|---|---|
| Amazon Bedrock | `Models__Provider=Bedrock`, `Models__Bedrock__Region=us-east-1`, and AWS credentials from the default chain or a profile named in `Models__Bedrock__Profile` |
| OpenAI | `Models__Provider=OpenAI`, `Models__OpenAI__ApiKey` |
| Any chat completions service, such as OpenRouter or Ollama | `Models__Provider=OpenAICompatible`, `Models__OpenAICompatible__BaseAddress=http://localhost:11434/v1`, and `Models__OpenAICompatible__ApiKey` if the service needs one |

`Models:MonthlyCapUsd` caps each household's spend per calendar month, for example `Models__MonthlyCapUsd=5`. It is only the initial default: a default saved on the admin [Settings](../self-hosting/admin/index.md#settings) page overrides it, and a household's own budget overrides both.

## Example: Google sign-in

Passkeys need only `Passkeys:ServerDomain` and `Passkeys:Origins`. Google sign-in is optional. Create an OAuth client in Google Cloud as described in the [Google sign-in steps](https://github.com/chrisdrobison/kung-food/blob/main/src/KungFood.Web/README.md#setting-up-google-sign-in), with redirect URI `https://<your host>/api/auth/google/callback`, then set:

```bash
Google__ClientId=<client id>.apps.googleusercontent.com
Google__ClientSecret=<client secret>
```

Set both or neither; setting only one fails startup. Without them, the Google button is hidden.

## Example: importing from Google Drive

Members can import files from Google Drive. This needs the Google sign-in client above plus two values from the same Google Cloud project:

1. In **APIs & Services > Library**, enable the **Google Drive API** and the **Google Picker API**.
2. In **APIs & Services > Credentials**, create an **API key**. Restrict it by **HTTP referrer** to `https://<your host>/*` and to the **Google Picker API** only. The key is public: the browser sends it to Google.
3. Add `https://<your host>` to the OAuth client's **Authorized JavaScript origins**, and the `https://www.googleapis.com/auth/drive.file` scope to the consent screen. Kung Food asks for no other Drive scope, so it can read only the files a member picks.
4. The **project number** is on the Cloud console's **Dashboard**, under Project info. It is a number, not the project's name or id.

```bash
GoogleDrive__ApiKey=<api key>
GoogleDrive__AppId=<project number>
```

Set both or neither; setting only one fails startup. Without them, or without the Google client, the Drive import source is hidden. Google must verify the `drive.file` consent screen before users outside your test users can use it.

## Example: scanning barcodes into the pantry

Members can scan product barcodes on the pantry page. On a household's first scan of a barcode, the server looks it up in [Open Food Facts](https://world.openfoodfacts.org); only the barcode and the server's IP address are sent. It needs no key and is enabled by default. To disable external lookups:

```bash
OpenFoodFacts__Enabled=false
```

Barcodes the household has already confirmed still resolve; unknown barcodes require choosing the food manually. `OpenFoodFacts__BaseUrl` points at a mirror.

## Example: email for password reset

Email is optional. It is used for password reset and for emailing [sign-up invites](../self-hosting/admin/sign-ups.md#sign-up-invites). Configure SMTP:

```bash
Smtp__Host=smtp.example.com
Smtp__Username=<user>
Smtp__Password=<password>
Smtp__From=Kung Food <kungfood@example.com>
```

Without `Smtp:Host`, no email is sent and the "Forgot password?" link is hidden. `Smtp:Host` without `Smtp:From` fails startup. The default port is 587 with STARTTLS; port 465 uses implicit TLS. Tested only against a local mail catcher so far.

The [compose file](../self-hosting/compose.md) sets these from `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD` and `SMTP_FROM` in `.env`.

## Local development

`./build.ps1 Run` starts the system through the Aspire AppHost, which configures the API and migrator. AppHost parameters, such as `google-client-id` or `models-anthropic-api-key`, are set with `aspire secret set`. They are listed at the end of the [reference](./reference.md#local-development-the-apphost) and aren't used in production.
