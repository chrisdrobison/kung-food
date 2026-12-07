var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj");

builder.Build().Run();
