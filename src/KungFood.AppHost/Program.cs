var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg18");

var database = postgres.AddDatabase("kungfood");

var migrator = builder.AddDotnetProject("migrator", "../KungFood.Migrator/KungFood.Migrator.csproj")
    .WithReference(database)
    .WaitFor(database);

builder.AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")
    .WithHttpEndpoint()
    .WithReference(database)
    .WaitFor(database)
    .WaitForCompletion(migrator)
    .WithHttpHealthCheck("/health");

builder.Build().Run();
