using System.Text;
using System.Text.Json;
using KungFood.DataSources.Models;
using KungFood.DataSources.Models.Bedrock;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.PlannerModelEvaluation;

/// <summary>
/// The product's own <see cref="IModelGateway"/>, built from the <c>Models</c> configuration: the named preset in model-configs.json
/// first, then environment variables over it. With a dry run the provider is a <see cref="DryRunChatClient"/>.
/// </summary>
public sealed class GatewayHost : IDisposable
{
    private readonly IHost _host;

    private GatewayHost(IHost host, IModelGateway gateway, DryRunChatClient? dryRun)
    {
        _host = host;
        Gateway = gateway;
        DryRun = dryRun;
    }

    public IModelGateway Gateway { get; }

    public DryRunChatClient? DryRun { get; }

    public static GatewayHost Create(Options options)
    {
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { DisableDefaults = true }
        );
        builder.Configuration.AddJsonStream(
            new MemoryStream(Encoding.UTF8.GetBytes(Preset(options.ModelConfig)))
        );
        builder.Configuration.AddEnvironmentVariables();
        DryRunChatClient? dry = null;
        if (options.DryRun)
        {
            dry = new DryRunChatClient();
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Models:Provider"] = "Bedrock" }
            );
            builder.Services.AddSingleton<IChatClient>(dry);
        }
        builder.Services.AddLogging();
        builder.AddKungFoodModels();
        if (!options.DryRun)
        {
            var provider = builder.Configuration["Models:Provider"];
            if (!string.Equals(provider, "Bedrock", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"Models:Provider is '{provider}'. This tool wires only Bedrock."
                );
            builder.AddKungFoodBedrockModels();
        }

        var host = builder.Build();
        return new GatewayHost(host, host.Services.GetRequiredService<IModelGateway>(), dry);
    }

    public void Dispose() => _host.Dispose();

    private static string Preset(string name)
    {
        var text = name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? File.ReadAllText(name)
            : File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "model-configs.json"));
        if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return text;
        using var all = JsonDocument.Parse(text);
        return all.RootElement.TryGetProperty(name, out var preset)
            ? preset.GetRawText()
            : throw new InvalidOperationException(
                $"No preset '{name}' in model-configs.json. Use one of: {string.Join(", ", all.RootElement.EnumerateObject().Select(p => p.Name))}, or a path to a .json file."
            );
    }
}
