namespace KungFood.DataSources.Postgres.Eaters;

internal static class EaterMapping
{
    public static Domain.Eaters.Eater ToDomain(this Eater row) =>
        new(
            row.Id,
            row.Name,
            row.AccountId,
            [.. row.DietaryFlags.Select(Enum.Parse<Domain.Eaters.DietaryFlag>).Order()]
        );

    public static Eater ToRow(this Domain.Eaters.Eater eater, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = eater.Id,
            Name = eater.Name,
            AccountId = eater.AccountId,
            DietaryFlags = [.. eater.DietaryFlags.Select(f => f.ToString())],
        };
}
