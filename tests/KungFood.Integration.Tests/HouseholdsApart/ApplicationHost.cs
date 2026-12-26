using Aspire.Hosting.Testing;
using KungFood.DataSources.Postgres;
using KungFood.Integration.Tests.UseCases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace KungFood.Integration.Tests.HouseholdsApart;

public static class ApplicationHost
{
    /// <summary>Builds the Postgres adapters as the application role connects; households' model keys are sealed with the test key unless another is given.</summary>
    public static async Task<ServiceProvider> Build(
        RunningSystem system,
        byte[]? modelKeySealingKey = null
    )
    {
        var connection = new NpgsqlConnectionStringBuilder(
            await system.App.GetConnectionStringAsync(Databases.AppResource)
        )
        {
            MaxPoolSize = 1,
            MinPoolSize = 0,
        };
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:kungfood"] = connection.ConnectionString;
        builder.AddKungFoodPostgres();
        builder.AddKungFoodHouseholdModelKeys(modelKeySealingKey ?? TestModelKeys.SealingKey);
        return builder.Services.BuildServiceProvider();
    }
}
