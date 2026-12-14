using Microsoft.EntityFrameworkCore.Metadata;

namespace KungFood.DataSources.Postgres;

internal static class HouseholdScope
{
    public static IReadOnlyProperty? PropertyOf(IReadOnlyEntityType type) =>
        type.ClrType == typeof(Households.Household)
            ? type.FindProperty("Id")
            : type.FindProperty("HouseholdId");
}
