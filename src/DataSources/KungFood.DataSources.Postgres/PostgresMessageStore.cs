using JasperFx;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;

namespace KungFood.DataSources.Postgres;

public static class PostgresMessageStore
{
    public const string DefaultSchema = "wolverine";

    public static void UseKungFoodPostgres(
        this WolverineOptions options, IConfiguration configuration, string schema = DefaultSchema)
    {
        var connectionString = configuration.GetConnectionString(PostgresServices.DatabaseName)
            ?? throw new InvalidOperationException($"Connection string '{PostgresServices.DatabaseName}' is missing.");

        options.PersistMessagesWithPostgresql(connectionString, schema);
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableLocalQueues();
        options.AutoBuildMessageStorageOnStartup = AutoCreate.None;
    }

    public static Task SetupMessageStoreAsync(this IHost host) => host.SetupResources();
}
