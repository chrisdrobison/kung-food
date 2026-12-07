using System.Reflection;
using JasperFx;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;

namespace KungFood.Infrastructure;

public static class MessagingExtensions
{
    public const string DefaultSchema = "wolverine";

    public static TBuilder AddMessaging<TBuilder>(
        this TBuilder builder,
        IEnumerable<Assembly> handlerAssemblies,
        string schema = DefaultSchema,
        Action<WolverineOptions>? configure = null) where TBuilder : IHostApplicationBuilder
    {
        var connectionString = builder.Configuration.GetConnectionString(InfrastructureExtensions.DatabaseName)
            ?? throw new InvalidOperationException($"Connection string '{InfrastructureExtensions.DatabaseName}' is missing.");
        var assemblies = handlerAssemblies.ToArray();

        builder.Services.AddWolverine(options =>
        {
            foreach (var assembly in assemblies)
                options.Discovery.IncludeAssembly(assembly);

            options.PersistMessagesWithPostgresql(connectionString, schema);
            options.UseEntityFrameworkCoreTransactions();
            options.Policies.AutoApplyTransactions();
            options.Policies.UseDurableLocalQueues();
            options.AutoBuildMessageStorageOnStartup = AutoCreate.None;
            configure?.Invoke(options);
        });

        return builder;
    }

    public static Task SetupMessageStoreAsync(this IHost host) => host.SetupResources();
}
