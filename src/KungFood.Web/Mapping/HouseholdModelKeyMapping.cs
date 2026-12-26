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
                    saved.Provider is { } provider
                        ? Enum.Parse<Contracts.HouseholdModelProvider>(provider.ToString())
                        : null,
                    saved.Region,
                    saved.Address,
                    saved.Model,
                    saved.HasKey,
                    saved.SavedAt,
                    saved.NeedsSavingAgain
                )
        );

    public static Domain.Models.HouseholdModelProvider ToDomain(
        this Contracts.HouseholdModelProvider provider
    ) => Enum.Parse<Domain.Models.HouseholdModelProvider>(provider.ToString());
}
