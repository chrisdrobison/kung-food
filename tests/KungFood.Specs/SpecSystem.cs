using System.Reflection;
using KungFood.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace KungFood.Specs;

public sealed class SpecSystem : IAsyncDisposable
{
    private readonly IHost _host;

    private SpecSystem(IHost host) => _host = host;

    public static async Task<SpecSystem> StartAsync(
        Action<IServiceCollection> registerFakes,
        params Assembly[] extraHandlerAssemblies)
    {
        var builder = Host.CreateApplicationBuilder();
        registerFakes(builder.Services);
        builder.Services.AddWolverine(options =>
        {
            options.Durability.Mode = DurabilityMode.MediatorOnly;
            options.ApplicationAssembly = ApplicationAssembly.Value;
            foreach (var assembly in extraHandlerAssemblies)
                options.Discovery.IncludeAssembly(assembly);
        });

        var host = builder.Build();
        await host.StartAsync();
        return new SpecSystem(host);
    }

    public Task Send(object command) => Bus.InvokeAsync(command);

    public Task<TResult> Send<TResult>(object command) => Bus.InvokeAsync<TResult>(command);

    public TFake Fake<TFake>() where TFake : notnull => _host.Services.GetRequiredService<TFake>();

    private IMessageBus Bus => _host.Services.GetRequiredService<IMessageBus>();

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
