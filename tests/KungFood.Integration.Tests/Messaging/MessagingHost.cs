using KungFood.DataSources.Postgres;
using KungFood.Interactors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Wolverine.EntityFrameworkCore;

namespace KungFood.Integration.Tests.Messaging;

public sealed class MessagingHost : IAsyncDisposable
{
    private MessagingHost(IHost host, ProbeLog log)
    {
        Host = host;
        Log = log;
    }

    public IHost Host { get; }

    public ProbeLog Log { get; }

    public static async Task DropSchema(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"DROP SCHEMA IF EXISTS {ProbeDbContext.Schema} CASCADE",
            connection
        );
        await command.ExecuteNonQueryAsync();
    }

    public static async Task PrepareSchema(string connectionString)
    {
        await DropSchema(connectionString);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"""
            CREATE SCHEMA {ProbeDbContext.Schema};
            CREATE TABLE {ProbeDbContext.Schema}.probes ("Id" uuid PRIMARY KEY);
            """,
            connection
        );
        await command.ExecuteNonQueryAsync();

        using var setup = Build(connectionString, new ProbeLog());
        await setup.SetupMessageStoreAsync();
    }

    public static async Task<MessagingHost> Start(
        string connectionString,
        Action<IServiceCollection>? replace = null
    )
    {
        var log = new ProbeLog();
        var host = Build(connectionString, log, replace);
        await host.StartAsync();
        return new MessagingHost(host, log);
    }

    public async Task Stop() => await Host.StopAsync();

    public async ValueTask DisposeAsync()
    {
        await Host.StopAsync();
        Host.Dispose();
    }

    private static IHost Build(
        string connectionString,
        ProbeLog log,
        Action<IServiceCollection>? replace = null
    )
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:kungfood"] = connectionString;
        builder.AddKungFoodPostgres();
        builder.AddKungFoodInteractors(options =>
        {
            options.Discovery.IncludeAssembly(typeof(MessagingHost).Assembly);
            options.UseKungFoodPostgres(builder.Configuration, ProbeDbContext.Schema);
            options.Durability.ScheduledJobPollingTime = TimeSpan.FromSeconds(1);
        });
        builder.Services.AddDbContextWithWolverineIntegration<ProbeDbContext>(options =>
            options.UseNpgsql(connectionString)
        );
        builder.Services.AddSingleton(log);
        replace?.Invoke(builder.Services);
        return builder.Build();
    }
}
