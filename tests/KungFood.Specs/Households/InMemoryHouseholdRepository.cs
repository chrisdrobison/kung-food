using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Specs.Households;

public sealed class InMemoryHouseholdRepository : IHouseholdRepository
{
    private readonly List<Household> _households = [];

    public IReadOnlyList<Household> All => _households;

    public void Add(Household household) => _households.Add(household);

    public void Join(Guid householdId, Member member)
    {
        var index = _households.FindIndex(h => h.Id == householdId);
        _households[index] = _households[index] with
        {
            Members = [.. _households[index].Members, member],
        };
    }

    public void Leave(Guid householdId, Guid accountId)
    {
        var index = _households.FindIndex(h => h.Id == householdId);
        _households[index] = _households[index] with
        {
            Members = [.. _households[index].Members.Where(m => m.AccountId != accountId)],
        };
    }

    public Task<Household?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_households.FirstOrDefault(h => h.Id == householdId));

    public Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _households.Any(h =>
                h.Id == householdId && h.Members.Any(m => m.AccountId == accountId)
            )
        );

    public Task<IReadOnlyList<Household>> ForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Household>>([
            .. _households
                .Where(h => h.Members.Any(m => m.AccountId == accountId))
                .OrderBy(h => h.Id),
        ]);
}
