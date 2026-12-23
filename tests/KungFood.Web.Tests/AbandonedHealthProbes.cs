using Amazon.Runtime;
using Amazon.S3;
using KungFood.DataSources.Blobs;
using KungFood.DataSources.GoogleCloudStorage;
using KungFood.DataSources.S3;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;

namespace KungFood.Web.Tests;

/// <summary>A health probe whose caller hangs up says nothing about the server's health.</summary>
public class AbandonedHealthProbes
{
    [Test]
    public async Task A_probe_the_caller_gave_up_on_is_not_logged_as_an_error()
    {
        var check = new HeldHealthCheck();
        var events = new CollectedLogEvents();
        using var stubbed = new StubbedWebRootSite();
        using var site = stubbed.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddHealthChecks().AddCheck("held", check);
                services.RemoveAll<ILogger>();
                services.AddSingleton<ILogger>(
                    new LoggerConfiguration()
                        .MinimumLevel.Debug()
                        .WriteTo.Sink(events)
                        .CreateLogger()
                );
            })
        );
        using var client = site.CreateClient();
        using var caller = new CancellationTokenSource();

        var probe = client.GetAsync("/health", caller.Token);
        await check.Started;
        await caller.CancelAsync();

        await Assert.That(async () => await probe).Throws<OperationCanceledException>();
        await Assert
            .That(events.TakeRequestLine("/health").Level)
            .IsEqualTo(LogEventLevel.Information);
    }

    [Test]
    [Arguments(BlobStoreProvider.S3)]
    [Arguments(BlobStoreProvider.GoogleCloudStorage)]
    public async Task A_cancelled_bucket_check_does_not_call_the_bucket_unreachable(
        BlobStoreProvider provider
    )
    {
        using var host = BuildHostWithBlobStore(provider);
        var registration = host
            .Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations.Single(r => r.Name == "blob-store");
        var check = registration.Factory(host.Services);

        await Assert
            .That(async () =>
                await check.CheckHealthAsync(
                    new HealthCheckContext { Registration = registration },
                    new CancellationToken(canceled: true)
                )
            )
            .Throws<OperationCanceledException>();
    }

    private static IHost BuildHostWithBlobStore(BlobStoreProvider provider)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration["GoogleCloudStorage:ServiceUrl"] = "http://localhost:9";
        builder.AddKungFoodBlobs();
        if (provider is BlobStoreProvider.S3)
        {
            builder.AddKungFoodS3();
            builder.Services.AddSingleton<IAmazonS3>(
                new AmazonS3Client(
                    new BasicAWSCredentials("stand-in", "stand-in"),
                    new AmazonS3Config { ServiceURL = "http://localhost:9" }
                )
            );
        }
        else
            builder.AddKungFoodGoogleCloudStorage();
        return builder.Build();
    }
}
