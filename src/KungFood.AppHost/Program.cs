using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// The tests turn this off, so they start empty and never touch a developer's data.
var persistData = builder.Configuration.GetValue("PersistData", true);

var postgres = builder
    .AddPostgres("postgres")
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg18")
    .WithPgWeb();

// The folder is named because WithDataVolume picks one from the image tag, and this tag is not a plain version.
if (persistData)
    postgres.WithVolume(VolumeNameGenerator.Generate(postgres, "data"), "/var/lib/postgresql");

var database = postgres.AddDatabase("kungfood");

// The migrator connects with the server's own role and creates this one. It owns nothing and cannot read the migration history.
const string appRole = "kungfood_app";
var appRolePassword = builder.AddParameter(
    "kungfood-app-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true
);
var appDatabase = builder.AddConnectionString(
    "kungfood-app",
    ReferenceExpression.Create(
        $"Host={postgres.Resource.PrimaryEndpoint.Property(EndpointProperty.Host)};Port={postgres.Resource.PrimaryEndpoint.Property(EndpointProperty.Port)};Username={appRole};Password={appRolePassword};Database=kungfood;Application Name=kungfood-api"
    )
);

const string blobBucket = "blobs";

// The secret the OAuth server derives its keys from. Changing it ends every connection an assistant has made.
var oauthKeySecret = builder.AddParameter(
    "oauth-key-secret",
    new GenerateParameterDefault { MinLength = 48, Special = false },
    secret: true,
    persist: true
);

// Seals the data protection keys and households' model keys. Changing it signs everyone out and loses the saved model keys.
var dataProtectionKeySecret = builder.AddParameter(
    "data-protection-key-secret",
    new GenerateParameterDefault { MinLength = 48, Special = false },
    secret: true,
    persist: true
);

var storage = builder
    .AddContainer("s3", "floci/floci", "2.7.0-compat")
    .WithHttpEndpoint(targetPort: 4566, name: "edge")
    .WithEnvironment("BLOB_BUCKET", blobBucket)
    // Credentials for the init script's CLI. Any non-empty pair is accepted, except a twelve-digit key.
    .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
    .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
    .WithEnvironment("AWS_DEFAULT_REGION", "us-east-1")
    .WithBindMount(
        "s3/create-buckets.sh",
        "/etc/floci/init/ready.d/create-buckets.sh",
        isReadOnly: true
    )
    // Healthy once the bucket exists, not when the emulator first answers.
    .WithHttpHealthCheck($"/{blobBucket}", endpointName: "edge");

if (persistData)
    storage
        .WithVolume(VolumeNameGenerator.Generate(storage, "data"), "/app/data")
        .WithEnvironment("FLOCI_STORAGE_MODE", "persistent");

// Cloud Storage stand-in for the Cloud Storage adapter's contracts; the API stays on S3.
builder
    .AddContainer("gcs", "floci/floci-gcp", "0.16.0-compat")
    .WithHttpEndpoint(targetPort: 4588, name: "api")
    .WithEnvironment("BLOB_BUCKET", blobBucket)
    .WithBindMount(
        "gcs/create-buckets.sh",
        "/etc/floci-gcp/init/ready.d/create-buckets.sh",
        isReadOnly: true
    )
    .WithHttpHealthCheck($"/storage/v1/b/{blobBucket}", endpointName: "api");

// Catches every email the API sends; nothing leaves the machine. The inbox and its REST API are the http endpoint.
var mail = builder
    .AddContainer("mailpit", "axllent/mailpit", "v1.35.1")
    .WithEndpoint(targetPort: 1025, scheme: "tcp", name: "smtp")
    .WithHttpEndpoint(targetPort: 8025, name: "inbox")
    .WithUrlForEndpoint("inbox", url => url.DisplayText = "Inbox")
    .WithHttpHealthCheck("/readyz", endpointName: "inbox");

var migrator = builder
    .AddDotnetProject("migrator", "../KungFood.Migrator/KungFood.Migrator.csproj")
    .WithReference(database)
    .WithEnvironment("AppRole__Password", appRolePassword)
    .WaitFor(database);

var api = builder
    .AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")
    .WithHttpEndpoint()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithReference(appDatabase, "kungfood")
    .WaitFor(database)
    .WaitForCompletion(migrator)
    .WaitFor(storage)
    .WaitFor(mail)
    .WithEnvironment("Smtp__Host", mail.GetEndpoint("smtp").Property(EndpointProperty.Host))
    .WithEnvironment("Smtp__Port", mail.GetEndpoint("smtp").Property(EndpointProperty.Port))
    .WithEnvironment("Smtp__From", "Kung Food <kungfood@example.test>")
    .WithEnvironment("Smtp__RequireTls", "false")
    .WithEnvironment("AWS__ServiceURL", storage.GetEndpoint("edge"))
    // The signing region, which a client pointed at a ServiceURL cannot derive.
    .WithEnvironment("AWS__AuthenticationRegion", "us-east-1")
    .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
    .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
    .WithEnvironment("BlobStore__Bucket", blobBucket)
    .WithEnvironment("OAuth__KeySecret", oauthKeySecret)
    .WithEnvironment("DataProtection__KeySecret", dataProtectionKeySecret)
    .WithHttpHealthCheck("/health")
    .WithUrls(context =>
        context.Urls.Add(
            new ResourceUrlAnnotation
            {
                Url = $"{context.GetEndpoint("http")!.Url}/scalar",
                DisplayText = "Scalar",
            }
        )
    );

var web = builder
    .AddViteApp("web", "../web")
    .WithNpm()
    .WithEnvironment("API_URL", api.GetEndpoint("http"))
    .WaitFor(api);

// The browser reaches the API through the dev server, so passkeys are created for the dev server's origin.
api.WithEnvironment("Passkeys__ServerDomain", "localhost")
    .WithEnvironment("Passkeys__Origins__0", web.GetEndpoint("http"));

// Fills the running system with a sample household; it runs only when started from the dashboard or the CLI.
builder
    .AddDotnetProject("sample-data", "../../tools/sample-data/SampleData.csproj")
    .WithEnvironment("KUNGFOOD_API_URL", api.GetEndpoint("http"))
    .WaitFor(api)
    .WithUrl(ReferenceExpression.Create($"{web.GetEndpoint("http")}"), "Open the app")
    .WithGenerateRecipesCommand()
    .WithExplicitStart();

// Declared only when set, so a system with no Google client starts without asking for them.
if (builder.Configuration["Parameters:google-client-id"] is { Length: > 0 })
{
    api.WithEnvironment("Google__ClientId", builder.AddParameter("google-client-id"))
        .WithEnvironment(
            "Google__ClientSecret",
            builder.AddParameter("google-client-secret", secret: true)
        );

    // Points sign-in at a stand-in provider; unset, the API uses Google.
    if (builder.Configuration["Google:Authority"] is { Length: > 0 } authority)
        api.WithEnvironment("Google__Authority", authority);
}

// Declared only when set, so a system with no Drive key starts without asking for them. Drive also needs the Google client above.
if (builder.Configuration["Parameters:google-drive-api-key"] is { Length: > 0 })
{
    api.WithEnvironment("GoogleDrive__ApiKey", builder.AddParameter("google-drive-api-key"))
        .WithEnvironment("GoogleDrive__AppId", builder.AddParameter("google-drive-app-id"));

    // Points the server at a stand-in for Drive's API; unset, it uses Google.
    if (builder.Configuration["GoogleDrive:ApiBase"] is { Length: > 0 } driveBase)
        api.WithEnvironment("GoogleDrive__ApiBase", driveBase);
}

// Points the server at a stand-in for Open Food Facts, or switches the barcode lookup off; unset, it asks Open Food Facts.
if (builder.Configuration["OpenFoodFacts:BaseUrl"] is { Length: > 0 } openFoodFactsBase)
    api.WithEnvironment("OpenFoodFacts__BaseUrl", openFoodFactsBase);
if (builder.Configuration["OpenFoodFacts:Enabled"] is { Length: > 0 } openFoodFactsEnabled)
    api.WithEnvironment("OpenFoodFacts__Enabled", openFoodFactsEnabled);

if (builder.Configuration["Admin:FirstAdminEmail"] is { Length: > 0 } firstAdmin)
    api.WithEnvironment("Admin__FirstAdminEmail", firstAdmin);

// The dev system answers model calls through Bedrock with the machine's own AWS credentials; nothing is probed until a call is made.
var modelProvider = builder.Configuration["Models:Provider"] is { Length: > 0 } named
    ? named
    : "Bedrock";
api.WithEnvironment("Models__Provider", modelProvider);

if (builder.Configuration["Models:MonthlyCapUsd"] is { Length: > 0 } cap)
    api.WithEnvironment("Models__MonthlyCapUsd", cap);

switch (modelProvider)
{
    case "Bedrock":
        api.WithEnvironment(
            "Models__Bedrock__Region",
            builder.Configuration["Models:Bedrock:Region"] is { Length: > 0 } region
                ? region
                : "us-east-1"
        );
        // Named so the emulator's stand-in AWS keys above do not shadow the real ones.
        api.WithEnvironment(
            "Models__Bedrock__Profile",
            builder.Configuration["Models:Bedrock:Profile"] is { Length: > 0 } profile
                ? profile
                : "default"
        );
        break;
    case "Anthropic"
        when builder.Configuration["Parameters:models-anthropic-api-key"] is { Length: > 0 }:
        api.WithEnvironment(
            "Models__Anthropic__ApiKey",
            builder.AddParameter("models-anthropic-api-key", secret: true)
        );
        break;
    case "OpenAI" when builder.Configuration["Parameters:models-openai-api-key"] is { Length: > 0 }:
        api.WithEnvironment(
            "Models__OpenAI__ApiKey",
            builder.AddParameter("models-openai-api-key", secret: true)
        );
        break;
    case "OpenAICompatible"
        when builder.Configuration["Models:OpenAICompatible:BaseAddress"]
            is { Length: > 0 } address:
        api.WithEnvironment("Models__OpenAICompatible__BaseAddress", address);
        if (builder.Configuration["Parameters:models-openai-compatible-api-key"] is { Length: > 0 })
            api.WithEnvironment(
                "Models__OpenAICompatible__ApiKey",
                builder.AddParameter("models-openai-compatible-api-key", secret: true)
            );
        break;
}

builder.Build().Run();
