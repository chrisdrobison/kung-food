using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Specs.Shopping;

[InheritsTests]
public sealed class InMemoryShoppingListContract : ShoppingListRepositoryContract
{
    protected override Task<IShoppingListRepository> CreateRepositoryAsync() =>
        Task.FromResult<IShoppingListRepository>(new InMemoryShoppingListRepository());

    protected override Task<Guid> NewHouseholdAsync() => Task.FromResult(Guid.NewGuid());
}
