using KungFood.Domain.Foods;

namespace KungFood.Repositories;

/// <summary>
/// Where each household keeps its own weights of foods ([ADR 0130](../../doc/decisions/0130-household-food-weights.md)): one volume
/// weight per food and preparation, one count weight per food, measure and preparation. Another household's weights are never reachable.
/// </summary>
public interface IHouseholdFoodWeightRepository
{
    Task<IReadOnlyList<HouseholdFoodWeight>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps the weight, replacing the household's weight of the same food and preparation when it is a volume, of the same measure and preparation when it is a count.</summary>
    Task SaveAsync(
        Guid householdId,
        HouseholdFoodWeight weight,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the weight of the food and preparation, whatever volume measure it was kept in when <paramref name="measure"/> is a volume. Nothing happens when there is none.</summary>
    Task RemoveAsync(
        Guid householdId,
        string foodId,
        string measure,
        string? preparation,
        CancellationToken cancellationToken = default
    );
}
