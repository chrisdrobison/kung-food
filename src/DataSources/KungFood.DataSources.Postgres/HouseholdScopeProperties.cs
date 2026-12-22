using Microsoft.EntityFrameworkCore.Metadata;

namespace KungFood.DataSources.Postgres;

internal static class HouseholdScopeProperties
{
    public static IReadOnlyProperty? FindHouseholdProperty(IReadOnlyEntityType type) =>
        type.ClrType == typeof(Households.Household)
            ? type.FindProperty("Id")
            : type.FindProperty("HouseholdId");
}
