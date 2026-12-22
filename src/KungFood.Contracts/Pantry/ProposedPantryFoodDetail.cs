namespace KungFood.Contracts;

/// <summary>A catalogue food a model saw in the photos.</summary>
/// <param name="FoodId">The catalogue food's id.</param>
/// <param name="Name">The food's name.</param>
/// <param name="StockedIn">The first location in the household's order that already stocks the food, or none.</param>
public sealed record ProposedPantryFoodDetail(string FoodId, string Name, Guid? StockedIn);
