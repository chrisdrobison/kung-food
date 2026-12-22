using KungFood.Application.DataProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The API host with data protection keeping its keys through the bus, as Program.cs wires it. The bus answers the list of keys from what
/// the test hands in (what an earlier site kept) and records what this site keeps.
/// </summary>
internal sealed class StoredKeysSite : IDisposable
{
    private readonly StubbedWebRootSite _built;
    private readonly WebApplicationFactory<Program> _site;

    public StoredKeysSite(
        IEnumerable<string>? keptBefore = null,
        string dataProtectionKeySecret = StubbedWebRootSite.DataProtectionKeySecret
    )
    {
        Bus.WhenInvokedMessageOf<ListDataProtectionKeys>()
            .RespondWith(new KeptDataProtectionKeys([.. keptBefore ?? []]));
        _built = new StubbedWebRootSite(
            storedKeys: true,
            dataProtectionKeySecret: dataProtectionKeySecret
        );
        _site = _built.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IMessageBus>();
                services.AddSingleton<IMessageBus>(Bus);
            })
        );
    }

    public TestMessageContext Bus { get; } = new();

    public IDataProtector Protector =>
        _site
            .Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("a purpose of the test");

    // A command invoked without an answer is recorded as itself, a query as the envelope that carried it.
    public IReadOnlyList<KeepDataProtectionKey> Kept =>
        [.. Bus.Invoked.OfType<KeepDataProtectionKey>()];

    public void Dispose()
    {
        _site.Dispose();
        _built.Dispose();
    }
}
