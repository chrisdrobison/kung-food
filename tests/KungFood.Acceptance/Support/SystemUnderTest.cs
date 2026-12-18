using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using KungFood.StandIns;

namespace KungFood.Acceptance.Support;

// The system always starts with Google set up against a stand-in provider, so the sign-in screens are the ones
// a configured server shows. The passkey journeys are unaffected by the extra button.
internal sealed class SystemUnderTest : IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);

    private DistributedApplication? _app;
    private StandInGoogle? _google;

    public Uri WebAddress { get; private set; } = null!;

    public Uri MailAddress { get; private set; } = null!;

    public async Task StartAsync()
    {
        using var cts = new CancellationTokenSource(StartupTimeout);
        _google = await StandInGoogle.StartAsync();
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            [
                $"--Parameters:google-client-id={StandInGoogle.ClientId}",
                $"--Parameters:google-client-secret={StandInGoogle.ClientSecret}",
                $"--Google:Authority={_google.Authority}",
                "--Models:Provider=None",
            ],
            cts.Token
        );
        // Lets the API fetch the stand-in recipe site on loopback. Only the system the tests build sets it; the AppHost never does.
        builder
            .Resources.Single(resource => resource.Name == "api")
            .Annotations.Add(
                new EnvironmentCallbackAnnotation("PageFetcher__AllowLoopbackForTests", () =>
                    "true"
                )
            );
        _app = await builder.BuildAsync(cts.Token);
        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);
        await _app.ResourceNotifications.WaitForResourceAsync(
            "web",
            KnownResourceStates.Running,
            cts.Token
        );
        WebAddress = _app.GetEndpoint("web", "http");
        MailAddress = _app.GetEndpoint("mailpit", "inbox");
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        if (_google is not null)
            await _google.DisposeAsync();
    }
}
