using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;
using TUnit.Core.Interfaces;

namespace KungFood.Integration.Tests;

public sealed class RunningSystem : IAsyncInitializer, IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private static int _starts;

    private DistributedApplication? _app;

    public static int Starts => Volatile.Read(ref _starts);

    public TimeSpan StartupTime { get; private set; }

    // Captured before any test runs, because a test may run the migrator again.
    public CustomResourceSnapshot MigratorAtStartup { get; private set; } = null!;

    // Stands in for Google, so sign-in is tested without calling it.
    public StandInGoogle Google { get; private set; } = null!;

    // Stands in for Drive's API, so importing from Drive is tested without calling Google.
    public StandInGoogleDrive Drive { get; private set; } = null!;

    // Stands in for Open Food Facts, so scanning a barcode is tested without calling it.
    public StandInOpenFoodFacts OpenFoodFacts { get; private set; } = null!;

    // Stands in for the model provider: the API reaches it as an OpenAI-compatible provider, so no real model is called.
    public StandInModel Model { get; private set; } = null!;

    // Stands in for the host a client's metadata document is on (claude.ai), so the OAuth server is tested without calling it.
    public StandInClientSite Clients { get; private set; } = null!;

    public DistributedApplication App =>
        _app ?? throw new InvalidOperationException("The system has not started.");

    /// <summary>Creates a signed-out browser on the web app.</summary>
    internal Browser CreateBrowser() => new(App.GetEndpoint("web", "http"));

    public async Task InitializeAsync()
    {
        Interlocked.Increment(ref _starts);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var cts = new CancellationTokenSource(StartupTimeout);
        Google = await StandInGoogle.StartAsync();
        Drive = await StandInGoogleDrive.StartAsync();
        OpenFoodFacts = await StandInOpenFoodFacts.StartAsync();
        Model = await StandInModel.StartAsync();
        Clients = await StandInClientSite.StartAsync();
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            [
                "--PersistData=false",
                $"--Parameters:google-client-id={StandInGoogle.ClientId}",
                $"--Parameters:google-client-secret={StandInGoogle.ClientSecret}",
                $"--Google:Authority={Google.Authority}",
                $"--Parameters:google-drive-api-key={StandInGoogleDrive.ApiKey}",
                $"--Parameters:google-drive-app-id={StandInGoogleDrive.AppId}",
                $"--GoogleDrive:ApiBase={Drive.ApiBase}",
                $"--OpenFoodFacts:BaseUrl={OpenFoodFacts.BaseUrl}",
                "--Admin:FirstAdminEmail=nobody@admin.example.test",
                "--Models:Provider=OpenAICompatible",
                $"--Models:OpenAICompatible:BaseAddress={Model.BaseAddress}",
            ],
            cts.Token
        );
        // Lets the API fetch the stand-in recipe site on loopback. Only this fixture sets it; the AppHost never does.
        builder
            .Resources.Single(resource => resource.Name == "api")
            .Annotations.Add(
                new EnvironmentCallbackAnnotation("KUNGFOOD_TEST_ALLOW_LOOPBACK", () => "true")
            );
        builder
            .Resources.Single(resource => resource.Name == "api")
            .Annotations.Add(
                new EnvironmentCallbackAnnotation("KUNGFOOD_TEST_CLIENT_METADATA_ORIGIN", () =>
                    Clients.Address.ToString()
                )
            );
        // The AppHost forwards no routes; the stand-in needs one per job, and they are free so a call never nears the cap.
        foreach (
            var capability in new[]
            {
                "ExtractRecipe",
                "ReadIngredientLines",
                "ReadRecipeFromImage",
            }
        )
        foreach (
            var (key, value) in new[]
            {
                ("Model", "stand-in"),
                ("InputPerMillionUsd", "0"),
                ("OutputPerMillionUsd", "0"),
            }
        )
            builder
                .Resources.Single(resource => resource.Name == "api")
                .Annotations.Add(
                    new EnvironmentCallbackAnnotation(
                        $"Models__Routing__{capability}__OpenAICompatible__{key}",
                        () => value
                    )
                );
        // Three hosts (the API and two use-case hosts) and hundreds of parallel tests come close to the default 100.
        builder
            .CreateResourceBuilder(
                (ContainerResource)builder.Resources.Single(resource => resource.Name == "postgres")
            )
            .WithArgs("-c", "max_connections=300");
        _app = await builder.BuildAsync(cts.Token);
        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("gcs", cts.Token);
        await _app.ResourceNotifications.WaitForResourceAsync(
            "web",
            KnownResourceStates.Running,
            cts.Token
        );
        MigratorAtStartup = GetSnapshot("migrator");
        StartupTime = clock.Elapsed;
    }

    private CustomResourceSnapshot GetSnapshot(string resource) =>
        App.ResourceNotifications.TryGetCurrentState(resource, out var state)
            ? state.Snapshot
            : throw new InvalidOperationException($"Resource '{resource}' has no state.");

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        if (Google is not null)
            await Google.DisposeAsync();
        if (Drive is not null)
            await Drive.DisposeAsync();
        if (OpenFoodFacts is not null)
            await OpenFoodFacts.DisposeAsync();
        if (Model is not null)
            await Model.DisposeAsync();
        if (Clients is not null)
            await Clients.DisposeAsync();
    }
}
