using KungFood.Repositories;

namespace KungFood.Interactors;

/// <summary>Reads the name of a person or a household as it is now, once for each id asked; null when it is gone.</summary>
internal sealed class DisplayNameLookup(
    IAccountRepository accounts,
    IHouseholdRepository households,
    CancellationToken cancellationToken
)
{
    private readonly Dictionary<Guid, string?> _people = [];
    private readonly Dictionary<Guid, string?> _houses = [];

    public async Task<string?> ReadPersonNameAsync(Guid accountId)
    {
        if (!_people.TryGetValue(accountId, out var name))
            _people[accountId] = name = (
                await accounts.FindAsync(accountId, cancellationToken)
            )?.DisplayName;
        return name;
    }

    public async Task<string?> ReadHouseholdNameAsync(Guid householdId)
    {
        if (!_houses.TryGetValue(householdId, out var name))
            _houses[householdId] = name = (
                await households.FindAsync(householdId, cancellationToken)
            )?.Name;
        return name;
    }
}
