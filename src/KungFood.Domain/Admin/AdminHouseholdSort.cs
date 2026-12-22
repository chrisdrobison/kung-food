namespace KungFood.Domain.Admin;

public enum AdminHouseholdSort
{
    /// <summary>Created newest first, unknown last, then name, then id.</summary>
    Newest,

    /// <summary>Spend this month highest first, then name, then id.</summary>
    Spend,

    /// <summary>Storage used highest first, then name, then id.</summary>
    Storage,
}
