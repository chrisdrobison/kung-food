using KungFood.Infrastructure;
using KungFood.Infrastructure.Persistence;
using KungFood.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddInfrastructure();
builder.AddMessaging([]);

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();
var context = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
var logger = scope.ServiceProvider.GetRequiredService<ILogger<KungFoodDbContext>>();

var pending = await context.Database.GetPendingMigrationsAsync();
logger.LogInformation("Pending migrations: {Count}", pending.Count());
await context.Database.MigrateAsync();
await host.SetupMessageStoreAsync();
logger.LogInformation("Database is up to date");
