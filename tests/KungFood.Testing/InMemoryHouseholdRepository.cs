using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Testing;

public sealed class InMemoryHouseholdRepository : IHouseholdRepository
{
    private readonly List<Household> _households = [];
    private readonly HashSet<(Guid Household, Guid Account)> _left = [];
    private readonly string? _nameOfAnyHousehold;

    public InMemoryHouseholdRepository() { }

    private InMemoryHouseholdRepository(string nameOfAnyHousehold) =>
        _nameOfAnyHousehold = nameOfAnyHousehold;

    // For tests whose subject is not membership: every id is a household of this name, and every account belongs to it until it leaves.
    // No adapter behaves so; a test about who may do what adds its households and members instead.
    public static InMemoryHouseholdRepository WhereEveryHouseholdExists(string name = "Test") =>
        new(name);

    public IReadOnlyList<Household> All => _households;

    public void Add(Household household) => _households.Add(household);

    public void Join(Guid householdId, Member member)
    {
        var index = IndexOf(householdId);
        _households[index] = _households[index] with
        {
            Members = [.. _households[index].Members, member],
        };
        _left.Remove((householdId, member.AccountId));
    }

    public void Leave(Guid householdId, Guid accountId)
    {
        var index = IndexOf(householdId);
        _households[index] = _households[index] with
        {
            Members = [.. _households[index].Members.Where(m => m.AccountId != accountId)],
        };
        _left.Add((householdId, accountId));
    }

    public Task<Household?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _households.FirstOrDefault(h => h.Id == householdId)
                ?? (
                    _nameOfAnyHousehold is null
                        ? null
                        : new Household(householdId, _nameOfAnyHousehold, [])
                )
        );

    public Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _nameOfAnyHousehold is null
                ? _households.Any(h =>
                    h.Id == householdId && h.Members.Any(m => m.AccountId == accountId)
                )
                : !_left.Contains((householdId, accountId))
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

    private int IndexOf(Guid householdId)
    {
        var index = _households.FindIndex(h => h.Id == householdId);
        if (index >= 0 || _nameOfAnyHousehold is null)
            return index;

        _households.Add(new Household(householdId, _nameOfAnyHousehold, []));
        return _households.Count - 1;
    }
}
