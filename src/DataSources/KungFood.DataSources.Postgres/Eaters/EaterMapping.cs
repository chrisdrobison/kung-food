namespace KungFood.DataSources.Postgres.Eaters;

internal static class EaterMapping
{
    public static Domain.Eaters.Eater ToDomain(this Eater row) =>
        new(
            row.Id,
            row.Name,
            row.AccountId,
            [.. row.DietaryFlags.Select(Enum.Parse<Domain.Eaters.DietaryFlag>).Order()]
        )
        {
            FoodExclusions =
            [
                .. row
                    .FoodExclusions.OrderBy(f => f.FoodId, StringComparer.Ordinal)
                    .Select(f => new Domain.Eaters.EaterFoodExclusion(f.FoodId, f.Kind)),
            ],
        };

    public static Eater ToRow(this Domain.Eaters.Eater eater, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = eater.Id,
            Name = eater.Name,
            AccountId = eater.AccountId,
            DietaryFlags = [.. eater.DietaryFlags.Select(f => f.ToString())],
            FoodExclusions =
            [
                .. eater.FoodExclusions.Select(f => new EaterFoodExclusion
                {
                    HouseholdId = householdId,
                    EaterId = eater.Id,
                    FoodId = f.FoodId,
                    Kind = f.Kind,
                }),
            ],
        };
}
