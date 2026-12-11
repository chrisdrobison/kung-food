using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

// Which accounts belong to which households; the one thing the household member policy asks of a household.
internal sealed class MemberRoster : IHouseholdRepository
{
    private readonly HashSet<(Guid Household, Guid Account)> _members = [];

    public void Add(Guid householdId, Guid accountId) => _members.Add((householdId, accountId));

    public Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_members.Contains((householdId, accountId)));

    public Task<Household?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<IReadOnlyList<Household>> ForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}
