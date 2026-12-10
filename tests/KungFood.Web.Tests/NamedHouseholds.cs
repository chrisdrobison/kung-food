using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

// Every household id is a household with this name and no members: enough for the handlers that read a household's name.
internal sealed class NamedHouseholds(string name) : IHouseholdRepository
{
    public Task<Household?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<Household?>(new Household(householdId, name, []));

    public Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(true);

    public Task<IReadOnlyList<Household>> ForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}
