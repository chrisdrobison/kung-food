using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace KungFood.DataSources.Postgres;

public static class PostgresRoles
{
    public const string AppRole = "kungfood_app";

    /// <summary>Gives the application role its login and password.</summary>
    public static async Task EnableAppRoleLoginAsync(this IHost host, string password)
    {
        var dataSource = host.Services.GetRequiredService<NpgsqlDataSource>();
        await using var build = dataSource.CreateCommand(
            "SELECT format('ALTER ROLE %I LOGIN PASSWORD %L', $1::text, $2::text)"
        );
        build.Parameters.AddWithValue(AppRole);
        build.Parameters.AddWithValue(password);
        var statement = (string)(await build.ExecuteScalarAsync())!;

        await using var alter = dataSource.CreateCommand(statement);
        await alter.ExecuteNonQueryAsync();
    }
}
