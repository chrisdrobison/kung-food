var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg18");

var database = postgres.AddDatabase("kungfood");

var migrator = builder.AddDotnetProject("migrator", "../KungFood.Migrator/KungFood.Migrator.csproj")
    .WithReference(database)
    .WaitFor(database);

var api = builder.AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")
    .WithHttpEndpoint()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithReference(database)
    .WaitFor(database)
    .WaitForCompletion(migrator)
    .WithHttpHealthCheck("/health")
    .WithUrls(context => context.Urls.Add(new ResourceUrlAnnotation
    {
        Url = $"{context.GetEndpoint("http")!.Url}/scalar",
        DisplayText = "Scalar",
    }));

var web = builder.AddViteApp("web", "../web")
    .WithNpm()
    .WithEnvironment("API_URL", api.GetEndpoint("http"))
    .WaitFor(api);

// The browser reaches the API through the dev server, so passkeys are created for the dev server's origin.
api.WithEnvironment("Passkeys__ServerDomain", "localhost")
    .WithEnvironment("Passkeys__Origins__0", web.GetEndpoint("http"));

builder.Build().Run();
