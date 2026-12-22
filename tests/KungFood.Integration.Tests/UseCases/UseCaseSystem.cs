using Aspire.Hosting.Testing;
using KungFood.DataSources.Blobs;
using KungFood.DataSources.Documents;
using KungFood.DataSources.Imaging;
using KungFood.DataSources.OpenFoodFacts;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.RecipePages;
using KungFood.DataSources.S3;
using KungFood.DataSources.SignalR;
using KungFood.DataSources.Smtp;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Interactors;
using KungFood.Repositories;
using KungFood.StandIns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using TUnit.Core.Interfaces;
using Wolverine;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The application without HTTP: the real handlers behind the real bus, over the Postgres and blob store the AppHost started,
/// connected as the application's role. One for the whole run; each test makes its own households.
/// What a test cannot run for real is scripted per test: <see cref="Pages"/> (no network), <see cref="Videos"/> (no program),
/// <see cref="Models"/> (no model call),
/// the failures of <see cref="Blobs"/>, <see cref="Images"/> and <see cref="Mail"/>, which wrap the real store, processor and sender, and the record in <see cref="Notices"/>.
/// Email goes to the Mailpit the AppHost started, which <see cref="Inbox"/> reads.
/// </summary>
public class UseCaseSystem : IAsyncInitializer, IAsyncDisposable
{
    // The API keeps its messages in the default schema; this host keeps its own so neither takes the other's.
    private readonly string _messageSchema;
    private readonly bool _openFoodFactsOn;

    private IHost? _host;
    private ScriptedBlobs? _blobs;
    private ScriptedImages? _images;
    private ScriptedNotices? _notices;
    private ScriptedMail? _mail;
    private MailpitInbox? _inbox;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    public UseCaseSystem()
        : this(new AmbientClock(), "usecases") { }

    protected UseCaseSystem(AmbientClock clock, string messageSchema, bool openFoodFactsOn = true)
    {
        Clock = clock;
        _messageSchema = messageSchema;
        _openFoodFactsOn = openFoodFactsOn;
    }

    /// <summary>The host's first admin email: nobody has it, so the accounts other tests make never take the empty InstanceAdmins table from the tests of it.</summary>
    public const string NobodyBecomesAdmin = "nobody@admin.example.test";

    public AmbientClock Clock { get; }

    public ScriptedPages Pages { get; } = new();

    public ScriptedVideos Videos { get; } = new();

    public ScriptedModels Models { get; } = new();

    public ScriptedBlobs Blobs => _blobs ?? throw new InvalidOperationException("Not started.");

    public ScriptedImages Images => _images ?? throw new InvalidOperationException("Not started.");

    public ScriptedNotices Notices =>
        _notices ?? throw new InvalidOperationException("Not started.");

    public ScriptedMail Mail => _mail ?? throw new InvalidOperationException("Not started.");

    public MailpitInbox Inbox => _inbox ?? throw new InvalidOperationException("Not started.");

    public async Task InitializeAsync()
    {
        using (var setup = await Build(Databases.AdminResource))
        {
            await setup.SetupMessageStoreAsync();
            await setup.GrantMessageStoreAccessAsync(_messageSchema);
        }
        _host = await Build(Databases.AppResource);
        _blobs = _host.Services.GetRequiredService<ScriptedBlobs>();
        _images = _host.Services.GetRequiredService<ScriptedImages>();
        _notices = _host.Services.GetRequiredService<ScriptedNotices>();
        _mail = _host.Services.GetRequiredService<ScriptedMail>();
        _inbox = new MailpitInbox(System.App.GetEndpoint("mailpit", "inbox"));
        await _host.StartAsync();
    }

    public async Task<TResult> Send<TResult>(object message)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<TResult>(message);
    }

    public async Task Send(object message)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    /// <summary>A port of the application, for what only an adapter can show behind a handler's own checks.</summary>
    public async Task<TResult> Through<TPort, TResult>(Func<TPort, Task<TResult>> use)
        where TPort : notnull
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await use(scope.ServiceProvider.GetRequiredService<TPort>());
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
        _inbox?.Dispose();
    }

    // The real adapter stays behind the stand-in; the stand-in is also reachable as its own type.
    private static void Wrap<TPort, TStandIn>(
        IServiceCollection services,
        Func<TPort, TStandIn> wrap
    )
        where TPort : class
        where TStandIn : class, TPort
    {
        var real = services.Single(d =>
            d.ServiceType == typeof(TPort) && d.IsKeyedService == false
        );
        services.Remove(real);
        services.AddSingleton(provider =>
        {
            var inner = (TPort)(
                real.ImplementationFactory?.Invoke(provider)
                ?? real.ImplementationInstance
                ?? ActivatorUtilities.CreateInstance(provider, real.ImplementationType!)
            );
            return wrap(inner);
        });
        services.AddSingleton<TPort>(provider => provider.GetRequiredService<TStandIn>());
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
            MaxPoolSize = 10,
            MinPoolSize = 0,
        }.ConnectionString;
        builder.Configuration["AWS:ServiceURL"] = System.App.GetEndpoint("s3", "edge").ToString();
        builder.Configuration["AWS:AuthenticationRegion"] = "us-east-1";
        builder.Configuration["ImageProcessing:AvifEffort"] = "0";
        var smtp = System.App.GetEndpoint("mailpit", "smtp");
        builder.Configuration["Smtp:Host"] = smtp.Host;
        builder.Configuration["Smtp:Port"] = smtp.Port.ToString();
        builder.Configuration["Smtp:From"] = "Kung Food <kungfood@example.test>";
        builder.Configuration["Smtp:RequireTls"] = "false";
        builder.Configuration["OpenFoodFacts:BaseUrl"] = System.OpenFoodFacts.BaseUrl;
        builder.Configuration["OpenFoodFacts:Enabled"] = _openFoodFactsOn ? "true" : "false";
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.AddKungFoodPostgres();
        builder.AddKungFoodBlobs();
        builder.AddKungFoodS3();
        builder.AddKungFoodRecipePages();
        builder.AddKungFoodDocuments();
        builder.AddKungFoodImaging();
        builder.AddKungFoodOpenFoodFacts();
        builder.AddKungFoodSignalR();
        builder.AddKungFoodSmtp();
        builder.Services.AddSingleton<IPageFetcher>(Pages);
        builder.Services.AddSingleton<IVideoReader>(Videos);
        builder.Services.AddSingleton<IModelGateway>(Models);
        builder.Services.AddSingleton(new ModelBudget());
        builder.Services.AddSingleton(new FirstAdminRule(NobodyBecomesAdmin));
        Wrap<IBlobStore, ScriptedBlobs>(builder.Services, inner => new ScriptedBlobs(inner));
        Wrap<IImageProcessor, ScriptedImages>(builder.Services, inner => new ScriptedImages(inner));
        Wrap<IEmailSender, ScriptedMail>(builder.Services, inner => new ScriptedMail(inner));
        Wrap<IHouseholdNotices, ScriptedNotices>(builder.Services, inner => new ScriptedNotices(
            inner
        ));
        builder.AddKungFoodInteractors(options =>
        {
            options.UseKungFoodPostgres(builder.Configuration, _messageSchema);
            options.Durability.Mode = DurabilityMode.Solo;
            options.DefaultExecutionTimeout = TimeSpan.FromSeconds(10);
        });
        return builder.Build();
    }
}
