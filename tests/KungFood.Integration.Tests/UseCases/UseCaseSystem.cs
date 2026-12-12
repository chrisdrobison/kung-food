using Aspire.Hosting.Testing;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.S3;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.RowLevelSecurity;
using KungFood.Interactors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using TUnit.Core.Interfaces;
using Wolverine;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The application without HTTP: the real handlers behind the real bus, over the Postgres and blob store the AppHost started,
/// connected as the application's role. One for the whole run; each test makes its own households.
/// </summary>
public sealed class UseCaseSystem : IAsyncInitializer, IAsyncDisposable
{
    // The API keeps its messages in the default schema; this host keeps its own so neither takes the other's.
    private const string MessageSchema = "usecases";

    private IHost? _host;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    public AmbientClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        using (var setup = await Build(Databases.AdminResource))
        {
            await setup.SetupMessageStoreAsync();
            await setup.GrantMessageStoreAccessAsync(MessageSchema);
        }
        _host = await Build(Databases.AppResource);
        await _host.StartAsync();
    }

    public async Task<TResult> Send<TResult>(object message)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<TResult>(message);
    }

    /// <summary>A member of a household nobody else uses.</summary>
    public async Task<Caller> NewHouseholdAsync() => (await TwoHouseholdsAsync()).First;

    public async Task<(Caller First, Caller Second)> TwoHouseholdsAsync()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        return (
            new Caller(seeded.AccountA, seeded.HouseholdA),
            new Caller(seeded.AccountB, seeded.HouseholdB)
        );
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is null)
            return;
        await _host.StopAsync();
        _host.Dispose();
    }

    private IHost Host => _host ?? throw new InvalidOperationException("Not started.");

    private async Task<IHost> Build(string resource)
    {
        // The SDK reads credentials from the environment; the emulator takes any non-empty pair.
        Environment.SetEnvironmentVariable("AWS_ACCESS_KEY_ID", "test");
        Environment.SetEnvironmentVariable("AWS_SECRET_ACCESS_KEY", "test");

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:kungfood"] = new NpgsqlConnectionStringBuilder(
            await System.App.GetConnectionStringAsync(resource)
        )
        {
            MaxPoolSize = 20,
            MinPoolSize = 0,
        }.ConnectionString;
        builder.Configuration["AWS:ServiceURL"] = System.App.GetEndpoint("s3", "edge").ToString();
        builder.Configuration["AWS:AuthenticationRegion"] = "us-east-1";
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.AddKungFoodPostgres();
        builder.AddKungFoodS3();
        builder.AddKungFoodInteractors(options =>
        {
            options.UseKungFoodPostgres(builder.Configuration, MessageSchema);
            options.Durability.Mode = DurabilityMode.Solo;
        });
        return builder.Build();
    }
}
