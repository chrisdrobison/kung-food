using JasperFx;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;

namespace KungFood.DataSources.Postgres;

public static class PostgresMessageStore
{
    public const string DefaultSchema = "wolverine";

    public static void UseKungFoodPostgres(
        this WolverineOptions options,
        IConfiguration configuration,
        string schema = DefaultSchema
    )
    {
        var connectionString = configuration
            .GetSection(PostgresConnectionOptions.Section)
            .Get<PostgresConnectionOptions>()
            ?.KungFood
            ?? throw new InvalidOperationException(
                $"Connection string '{PostgresServices.DatabaseName}' is missing."
            );

        options.PersistMessagesWithPostgresql(connectionString, schema);
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableLocalQueues();
        options.AutoBuildMessageStorageOnStartup = AutoCreate.None;
    }

    public static Task SetupMessageStoreAsync(this IHost host) => host.SetupResources();

    // Wolverine's tables are written by the application's role and hold no household rows.
    public static async Task GrantMessageStoreAccessAsync(
        this IHost host,
        string schema = DefaultSchema
    )
    {
        var dataSource = host.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = dataSource.CreateCommand(
            $"""
            GRANT USAGE ON SCHEMA {schema} TO {PostgresRoles.AppRole};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA {schema} TO {PostgresRoles.AppRole};
            GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA {schema} TO {PostgresRoles.AppRole};
            ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {PostgresRoles.AppRole};
            ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} GRANT USAGE, SELECT ON SEQUENCES TO {PostgresRoles.AppRole};
            """
        );
        await command.ExecuteNonQueryAsync();
    }
}
