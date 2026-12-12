using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Specs.Planning;

[InheritsTests]
public sealed class InMemoryWeekPlanContract : WeekPlanRepositoryContract
{
    protected override Task<IWeekPlanRepository> CreateRepositoryAsync() =>
        Task.FromResult<IWeekPlanRepository>(new InMemoryWeekPlanRepository());

    protected override Task<Guid> NewHouseholdAsync() => Task.FromResult(Guid.NewGuid());
}
