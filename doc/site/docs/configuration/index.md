---
title: Configuration
description: How Kung Food reads its settings, with two worked examples.
---

# Configuration

Kung Food is two programs: the **API**, which also serves the web app, and the **migrator**, which brings the database up to date and exits. Both read their settings the standard ASP.NET Core way. Every setting is listed in the [configuration reference](./reference.md), which is generated from the code.

## Where settings come from

Each program reads, in this order, with a later source winning:

1. `appsettings.json` beside the program.
2. `appsettings.<Environment>.json`, where the environment is `ASPNETCORE_ENVIRONMENT` (`Production` when unset).
3. Environment variables.
4. Command-line arguments.

In a container, environment variables are the usual route. A setting's key has sections separated by `:`, such as `Models:Provider`. As an environment variable, each `:` becomes a double underscore:

```bash
Models__Provider=Anthropic
```

A list is set by position, counting from 0:

```bash
Passkeys__Origins__0=https://recipes.example.com
```

Keep secrets, such as `OAuth:KeySecret` and the API keys, in environment variables or your platform's secret store, never in a committed `appsettings.json`. The reference marks each secret and the minimum length the API insists on; the API refuses to start when a required setting is missing or a secret is too short.

## Settings the libraries read

A few settings belong to the libraries Kung Food uses and are not in the reference:

- **The blob store** is reached with the AWS SDK, which reads its own `AWS` section (`AWS__Region`, or `AWS__ServiceURL` for an S3-compatible store) and the usual AWS credentials, such as `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY`. See the [AWS SDK for .NET configuration guide](https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/net-dg-config-netcore.html). Kung Food adds only `BlobStore:Bucket`.
- **Telemetry** goes to an OpenTelemetry collector when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. See the [OpenTelemetry exporter settings](https://opentelemetry.io/docs/specs/otel/protocol/exporter/).
- **The web server and logging** are ASP.NET Core's: `ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`, `Kestrel` and `Logging`. See [Configuration in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/configuration/).

## Example: choose a model provider

Model features, such as reading a recipe from a photo or naming the foods on a pantry shelf, need a model provider. With none, `Models:Provider` is `None` and those features are unavailable; everything else works. To use Anthropic's API:

```bash
Models__Provider=Anthropic
Models__Anthropic__ApiKey=<your Anthropic API key>
```

The other providers follow the same pattern:

| Provider | Settings |
|---|---|
| Amazon Bedrock | `Models__Provider=Bedrock`, `Models__Bedrock__Region=us-east-1`, and AWS credentials from the default chain or a profile named in `Models__Bedrock__Profile` |
| OpenAI | `Models__Provider=OpenAI`, `Models__OpenAI__ApiKey` |
| Any chat completions service, such as OpenRouter or Ollama | `Models__Provider=OpenAICompatible`, `Models__OpenAICompatible__BaseAddress=http://localhost:11434/v1`, and `Models__OpenAICompatible__ApiKey` if the service needs one |

Each household may spend up to `Models:MonthlyCapUsd` a calendar month; raise it with, for example, `Models__MonthlyCapUsd=5`. That is the starting value: once an admin saves a default on the [Settings](../self-hosting/admin/index.md#settings) page it wins, and a household's own budget wins over both.

## Example: Google sign-in

Passkeys work with no setup beyond `Passkeys:ServerDomain` and `Passkeys:Origins`. Signing in with Google is optional. First create an OAuth client in Google Cloud, as the [Google sign-in steps](https://github.com/chrisdrobison/kung-food/blob/main/src/KungFood.Web/README.md#setting-up-google-sign-in) describe, with the redirect URI `https://<your host>/api/auth/google/callback`. Then give the API both halves:

```bash
Google__ClientId=<client id>.apps.googleusercontent.com
Google__ClientSecret=<client secret>
```

Set both or neither: one without the other stops the API at start-up. With neither, the sign-in page shows no Google button.

## Example: importing from Google Drive

Members can pick files in Google Drive and import them. It needs the Google sign-in client above, and two more values from the same Google Cloud project:

1. In **APIs & Services > Library**, enable the **Google Drive API** and the **Google Picker API**.
2. In **APIs & Services > Credentials**, create an **API key**. Restrict it by **HTTP referrer** to `https://<your host>/*` and to the **Google Picker API** only. The key is public: the browser sends it to Google.
3. Add `https://<your host>` to the OAuth client's **Authorized JavaScript origins**, and the `https://www.googleapis.com/auth/drive.file` scope to the consent screen. Kung Food asks for no other Drive scope, so it can read only the files a member picks.
4. The **project number** is on the Cloud console's **Dashboard**, under Project info. It is a number, not the project's name or id.

```bash
GoogleDrive__ApiKey=<api key>
GoogleDrive__AppId=<project number>
```

Set both or neither: one without the other stops the API at start-up. Without them, or without the Google client, the import page offers no Drive source. Google reviews the `drive.file` consent screen before people outside your own test users can use it.

## Example: scanning barcodes into the pantry

A member can scan a product's barcode on the pantry page. The first time a household scans a barcode, the server asks [Open Food Facts](https://world.openfoodfacts.org), a public database, what the product is; the barcode and the server's address reach it, nothing else. It needs no key and is on by default. To ask nobody outside, set:

```bash
OpenFoodFacts__Enabled=false
```

Barcodes a household has confirmed are still proposed to it, and any other barcode is then unknown, so the member chooses the food. `OpenFoodFacts__BaseUrl` points the server at a mirror.

## Example: email for password reset

Email is optional and has one use: the "Forgot password?" link on the sign-in page, which emails a link to set a new password. Give the API an SMTP server and the address to send from:

```bash
Smtp__Host=smtp.example.com
Smtp__Username=<user>
Smtp__Password=<password>
Smtp__From=Kung Food <kungfood@example.com>
```

With no `Smtp:Host` the API sends no email and the sign-in page shows no link. A host with no `Smtp:From` stops the API at start-up. The port is 587 with STARTTLS unless `Smtp:Port` says otherwise; 465 uses TLS from the start. This has been run against a local mail catcher only, not yet against a real mail server.

The [compose file](../self-hosting/compose.md) sets these from `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD` and `SMTP_FROM` in `.env`.

## Running it on your own machine

A developer starts everything with `./build.ps1 Run`, and the Aspire AppHost sets the API's and the migrator's settings for them. Its parameters, such as `google-client-id` or `models-anthropic-api-key`, are set with `dotnet user-secrets` on the AppHost project. They are listed at the end of the [reference](./reference.md#local-development-the-apphost); Production never reads them.
