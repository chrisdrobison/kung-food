using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Specs.Models;

[InheritsTests]
public sealed class InMemoryModelUsageContract : ModelUsageRepositoryContract
{
    protected override Task<IModelUsageRepository> CreateRepositoryAsync() =>
        Task.FromResult<IModelUsageRepository>(new InMemoryModelUsageRepository());

    protected override Task<Guid> NewHouseholdAsync() => Task.FromResult(Guid.NewGuid());
}
