# Projects and references

Every box is a project in `KungFood.slnx` (of `tools/`, only sample data is drawn), the web app in `src/web`, or something the AppHost starts. An arrow from A to B means A has a project reference to B in its `.csproj`. The arrows are the allow-list in `tests/KungFood.Architecture.Tests/DependencyRules.cs`, which fails on any other reference. Names drop the `KungFood.` prefix. Update this page in the same change as a reference or project changes.

```mermaid
flowchart TB
    subgraph Hosts["Hosts"]
        AppHost["AppHost<br/>starts the system"]
        Web["Web<br/>HTTP API, composition root"]
        Migrator["Migrator<br/>applies migrations"]
    end

    subgraph Core["Core"]
        Interactors["Interactors<br/>handlers"]
        Application["Application<br/>messages, refusals"]
        Repositories["Repositories<br/>ports"]
        Domain["Domain"]
        Kitchen["Kitchen<br/>quantities"]
    end

    subgraph Sources["Data sources"]
        Postgres["DataSources.Postgres"]
        Blobs["DataSources.Blobs"]
        S3["DataSources.S3"]
        GoogleCloudStorage["DataSources.GoogleCloudStorage"]
        Imaging["DataSources.Imaging"]
        PageFetcher["DataSources.PageFetcher"]
        YtDlp["DataSources.YtDlp"]
        Models["DataSources.Models"]
        ModelsBedrock["DataSources.Models.Bedrock"]
        ModelsAnthropic["DataSources.Models.Anthropic"]
        ModelsOpenAI["DataSources.Models.OpenAI"]
        RecipePages["DataSources.RecipePages"]
        Documents["DataSources.Documents"]
        SignalR["DataSources.SignalR"]
        Smtp["DataSources.Smtp"]
        GoogleDrive["DataSources.GoogleDrive"]
        OpenFoodFacts["DataSources.OpenFoodFacts"]
    end

    Contracts["Contracts<br/>API request and response types"]
    SampleData["tools/sample-data<br/>fills a system"]
    Defaults["ServiceDefaults"]
    Acceptance["Acceptance (tests)<br/>Gherkin journeys, Playwright"]

    Acceptance --> AppHost
    SampleData --> Contracts

    Web --> Application
    Web --> Interactors
    Web --> Contracts
    Web --> Defaults
    Web --> Postgres
    Web --> Blobs
    Web --> S3
    Web --> GoogleCloudStorage
    Web --> Imaging
    Web --> PageFetcher
    Web --> YtDlp
    Web --> Models
    Web --> ModelsBedrock
    Web --> ModelsAnthropic
    Web --> ModelsOpenAI
    Web --> RecipePages
    Web --> Documents
    Web --> SignalR
    Web --> Smtp
    Web --> GoogleDrive
    Web --> OpenFoodFacts
    Migrator --> Postgres
    Migrator --> Defaults
    Interactors --> Application
    Interactors --> Domain
    Interactors --> Kitchen
    Interactors --> Repositories
    Application --> Domain
    Application --> Kitchen
    Repositories --> Domain
    Repositories --> Kitchen
    Postgres --> Domain
    Postgres --> Kitchen
    Postgres --> Repositories
    SignalR --> Domain
    SignalR --> Kitchen
    SignalR --> Repositories
    Smtp --> Domain
    Smtp --> Kitchen
    Smtp --> Repositories
    GoogleDrive --> Domain
    GoogleDrive --> Kitchen
    GoogleDrive --> Repositories
    OpenFoodFacts --> Domain
    OpenFoodFacts --> Kitchen
    OpenFoodFacts --> Repositories
    Blobs --> Domain
    Blobs --> Kitchen
    Blobs --> Repositories
    S3 --> Blobs
    GoogleCloudStorage --> Blobs
    GoogleCloudStorage --> Domain
    GoogleCloudStorage --> Kitchen
    GoogleCloudStorage --> Repositories
    S3 --> Domain
    S3 --> Kitchen
    S3 --> Repositories
    Imaging --> Domain
    Imaging --> Repositories
    PageFetcher --> Domain
    PageFetcher --> Kitchen
    PageFetcher --> Repositories
    YtDlp --> Domain
    YtDlp --> Kitchen
    YtDlp --> Repositories
    Models --> Domain
    Models --> Kitchen
    Models --> Repositories
    ModelsBedrock --> Domain
    ModelsBedrock --> Kitchen
    ModelsBedrock --> Repositories
    ModelsAnthropic --> Domain
    ModelsAnthropic --> Kitchen
    ModelsAnthropic --> Repositories
    ModelsOpenAI --> Domain
    ModelsOpenAI --> Kitchen
    ModelsOpenAI --> Repositories
    RecipePages --> Domain
    RecipePages --> Repositories
    Documents --> Domain
    Documents --> Repositories
    Domain --> Kitchen

    Vue["Vue web app<br/>src/web"]
    PG[("PostgreSQL")]
    Blob[("Blob store<br/>S3 API or Cloud Storage")]
    Mail[("Mail server<br/>SMTP")]
    Codecs["Image codecs<br/>managed, in process"]
    Sites["Public web pages<br/>HTTP, behind the address guards"]

    Vue -. "HTTP, generated client" .-> Web
    Postgres -. "EF Core, Npgsql" .-> PG
    S3 -. "S3 API" .-> Blob
    GoogleCloudStorage -. "Cloud Storage API" .-> Blob
    Smtp -. "MailKit, SMTP" .-> Mail
    Imaging -. "Meziantou.Framework.Imaging" .-> Codecs
    PageFetcher -. "HTTP, public addresses only" .-> Sites
    YtDlp -. "yt-dlp on the PATH, run as a process" .-> Sites
    ModelsBedrock -. "Bedrock Converse API" .-> Providers["Model providers<br/>Bedrock, Anthropic, OpenAI, OpenRouter, Ollama"]
    ModelsAnthropic -. "Anthropic API" .-> Providers
    ModelsOpenAI -. "chat completions API" .-> Providers
    RecipePages -. "AngleSharp, System.Text.Json" .-> Pages["Page HTML<br/>parsed in process"]
    Documents -. "PdfPig, Open XML SDK" .-> Files["Uploaded PDF and Word files<br/>parsed in process"]
    SampleData -. "HTTP" .-> Web
    AppHost -. "starts on request" .-> SampleData
    AppHost -. "starts" .-> Web
    AppHost -. "starts" .-> Migrator
    AppHost -. "starts" .-> Vue
    AppHost -. "starts" .-> PG
    AppHost -. "starts" .-> Blob
    AppHost -. "starts" .-> Mail
    Acceptance -. "drives in a browser" .-> Vue
```

Solid arrows are project references. Dotted arrows are not: the web app calls the API over HTTP, a data source talks to its service at run time, and the AppHost starts things by path or image and references no project.

`DataSources.Documents` takes the text out of an uploaded PDF (PdfPig, Apache-2.0) or Word `.docx` file (Open XML SDK, MIT) behind `IDocumentTextReader` and is registered by the web host ([ADR 0030](../decisions/0030-importing-an-uploaded-file.md)) and reads the recipes of a Paprika export (`System.IO.Compression`, no package) behind `IPaprikaRecipeReader` ([ADR 0067](../decisions/0067-paprika-export-file.md)); its test project `KungFood.Documents.Tests` builds its files at run time and needs no Docker. `DataSources.Imaging` is registered by the web host; `BuildImportDraft` calls the image processor to make the picture a vision model reads ([ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)) and `RecipePhotosHandlers` calls it to make a recipe photo's sized copies and preview ([ADR 0033](../decisions/0033-recipe-photos.md)); `DataSources.Documents` also finds the pages and pictures of a file with no text behind `IDocumentPictureReader`. `DataSources.RecipePages` is registered by the web host; `BuildImportDraft` calls the page reader ([ADR 0021](../decisions/0021-recipe-page-reader.md)). `DataSources.SignalR` holds the hub, the `ILiveNotices` adapter and `AddKungFoodSignalR`; the web host registers it and maps the hub at `/api/households/{householdId}/live` under the household member policy ([ADR 0049](../decisions/0049-live-shopping-list.md)). `DataSources.Smtp` sends the plain-text email of a password reset over SMTP with MailKit behind `IEmailSender` and is registered by the web host, which sends nothing when `Smtp:Host` is not set ([ADR 0120](../decisions/0120-password-reset-by-emailed-link.md)). `DataSources.GoogleDrive` reads a file a member picked in Google Drive with the member's own token behind `IDriveFileReader` and is registered by the web host, which offers Drive only when it is set up ([ADR 0125](../decisions/0125-google-drive-import.md)). `DataSources.OpenFoodFacts` asks the public Open Food Facts database what a scanned barcode is behind `IProductLookup` and is registered by the web host ([ADR 0142](../decisions/0142-barcode-scan-into-the-pantry.md)). In development the blob store is the `floci` S3 emulator and the mail server is Mailpit. The TypeScript port of Kitchen lives in `src/web/src/kitchen/`, so it is inside the Vue app box. Both engines read the golden tables in `src/fixtures/kitchen/`. `tools/food-weights` is a console script outside `src/` (so outside the dependency rules) that references Kitchen and writes `food-weights.json` from USDA files ([ADR 0046](../decisions/0046-food-weights.md)); its test project `KungFood.FoodWeights.Tests` needs no Docker. `tools/sample-data` is the other: a console program that references Contracts, is started by the AppHost by path and fills the system through the HTTP API ([ADR 0170](../decisions/0170-sample-data-goes-through-the-api.md)). `DataSources.PageFetcher` fetches the page of an import and refuses any address that is not public ([ADR 0020](../decisions/0020-guarded-page-fetch.md)); its test project `KungFood.PageFetcher.Tests` serves pages from a local server and needs no Docker. `DataSources.YtDlp` reads a YouTube video behind `IVideoReader` by running the program yt-dlp when it is on the PATH, and is registered by the web host ([ADR 0164](../decisions/0164-youtube-videos-are-read-with-yt-dlp.md)); its test project `KungFood.YtDlp.Tests` stands a shell script in for the program and needs no Docker. `DataSources.Models` is the one `IModelGateway` over `IChatClient` and holds no vendor SDK; each provider library builds an `IChatClient` from its SDK and registers it, and cannot reference the gateway library, so the web host wires the one `Models:Provider` names ([ADR 0023](../decisions/0023-model-gateway.md)). Imports call it for page gaps, unsure lines and, with attachments, for scans and photos. Their tests, `KungFood.Models.Tests`, use a stand-in chat client and a local chat-completions server and need no Docker.

Only the acceptance tests are drawn among the test projects: they reference the AppHost and nothing else of ours, plus `KungFood.StandIns`, a library of stand-ins for outside services (Google) that references nothing of ours, and they see the system only through the browser (`AcceptanceRules`). The other test projects are described in [tests/README.md](../../tests/README.md).
