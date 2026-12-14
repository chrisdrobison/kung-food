using System.Reflection;
using Aspire.Hosting.Testing;
using KungFood.DataSources.Postgres;
using KungFood.Integration.Tests.HouseholdScoping;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public static class ApplicationHost
{
    public static async Task<ServiceProvider> Build(RunningSystem system)
    {
        var connection = new NpgsqlConnectionStringBuilder(
            await system.App.GetConnectionStringAsync(
                RunsWithoutRowLevelSecurity() ? Databases.AdminResource : Databases.AppResource
            )
        )
        {
            MaxPoolSize = 1,
            MinPoolSize = 0,
        };
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:kungfood"] = connection.ConnectionString;
        builder.AddKungFoodPostgres();
        return builder.Services.BuildServiceProvider();
    }

    private static bool RunsWithoutRowLevelSecurity() =>
        TestContext.Current?.Metadata.TestDetails.ClassType.GetCustomAttribute<WithoutRowLevelSecurityAttribute>()
            is not null;
}
