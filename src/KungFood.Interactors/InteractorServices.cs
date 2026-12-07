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
            configure?.Invoke(options);
        });
}
