using System.Reflection;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Messaging;

// A recipe repository of which only the existence check is asked, and every recipe exists.
public class EveryRecipeExists : DispatchProxy
{
    public static IRecipeRepository Create() => Create<IRecipeRepository, EveryRecipeExists>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod?.Name == nameof(IRecipeRepository.ExistsAsync)
            ? Task.FromResult(true)
            : throw new NotSupportedException(targetMethod?.Name);
}
