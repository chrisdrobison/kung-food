namespace KungFood.Domain.Admin;

/// <summary>Picks the households an instance admin should look at.</summary>
public static class HouseholdCheckRules
{
    /// <summary>Takes those that reached a limit, then those close to one, then the suspended ones, each group by name then id; a suspended household stands once, as suspended.</summary>
    public static HouseholdsToCheck ChooseHouseholds(IEnumerable<HouseholdUse> households)
    {
        var worth = households
            .Where(h => h.Suspended || FindFullest(h) != LimitUse.Fine)
            .OrderBy(h => h.Suspended)
            .ThenByDescending(h => h.Suspended ? LimitUse.Fine : FindFullest(h))
            .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(h => h.Id)
            .ToList();
        return new HouseholdsToCheck([.. worth.Take(HouseholdsToCheck.Size)], worth.Count);
    }

    private static LimitUse FindFullest(HouseholdUse household) =>
        household.BudgetUse > household.StorageUse ? household.BudgetUse : household.StorageUse;
}
