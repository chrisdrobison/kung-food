using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace KungFood.Interactors;

public static class InteractorServices
{
    public static void AddKungFoodInteractors(
        this IHostApplicationBuilder builder, Action<WolverineOptions>? configure = null) =>
        builder.Services.AddWolverine(options =>
        {
            options.Discovery.IncludeAssembly(typeof(InteractorServices).Assembly);

            // The adapter is internal to its data source, so generated code cannot construct it.
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAccountRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IEaterRepository>();

            configure?.Invoke(options);
        });
}
