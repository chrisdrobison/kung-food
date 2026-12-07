var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithImage("pgvector/pgvector").WithImageTag("pg18");

var database = postgres.AddDatabase("kungfood");

// The migrator connects with the server's own role and creates this one. It owns nothing and cannot bypass row-level security.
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

var storage = builder
    .AddContainer("s3", "floci/floci", "2.6.0-compat")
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
    .WithEnvironment("AWS__ServiceURL", storage.GetEndpoint("edge"))
    // The signing region, which a client pointed at a ServiceURL cannot derive.
    .WithEnvironment("AWS__AuthenticationRegion", "us-east-1")
    .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
    .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
    .WithEnvironment("BlobStore__Bucket", blobBucket)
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

builder.Build().Run();
