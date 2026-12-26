using KungFood.Contracts;
using KungFood.Domain.Models;

namespace KungFood.Web.Mapping;

internal static class HouseholdModelKeyMapping
{
    public static HouseholdModelKeyStatus ToStatus(this SavedHouseholdModelKey? saved) =>
        new(
            saved is null
                ? null
                : new HouseholdModelKeyDetail(
                    Enum.Parse<Contracts.HouseholdModelProvider>(saved.Provider.ToString()),
                    saved.Region,
                    saved.Address,
                    saved.HasKey,
                    saved.SavedAt,
                    saved.NeedsSavingAgain
                )
        );

    public static Domain.Models.HouseholdModelProvider ToDomain(
        this Contracts.HouseholdModelProvider provider
    ) => Enum.Parse<Domain.Models.HouseholdModelProvider>(provider.ToString());
}
