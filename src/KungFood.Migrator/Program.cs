using KungFood.DataSources.Postgres;
using KungFood.DataSources.Postgres.Admin;
using KungFood.DataSources.Postgres.Foods;
using KungFood.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddKungFoodPostgres();
builder.Services.AddWolverine(options => options.UseKungFoodPostgres(builder.Configuration));

using var host = builder.Build();

if (args is ["grant-admin", ..])
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine("Usage: grant-admin <email>");
        return 2;
    }

    return await host.GrantAdminAsync(args[1], Console.Out);
}

await using var scope = host.Services.CreateAsyncScope();
var context = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
var logger = scope.ServiceProvider.GetRequiredService<ILogger<KungFoodDbContext>>();

var pending = await context.Database.GetPendingMigrationsAsync();
logger.LogInformation("Pending migrations: {Count}", pending.Count());
await context.Database.MigrateAsync();
await host.LoadFoodCatalogueAsync();
await host.SetupMessageStoreAsync();
await host.GrantMessageStoreAccessAsync();
await host.EnableAppRoleLoginAsync(
    builder.Configuration.GetSection(AppRoleOptions.Section).Get<AppRoleOptions>()?.Password
        ?? throw new InvalidOperationException("AppRole:Password is missing.")
);
logger.LogInformation("Database is up to date");
return 0;
