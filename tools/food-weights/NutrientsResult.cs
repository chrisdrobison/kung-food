namespace KungFood.FoodWeights;

/// <summary>The text of the nutrients file and the report of the run that made it.</summary>
public sealed record NutrientsResult(string Json, NutrientsReport Report);
