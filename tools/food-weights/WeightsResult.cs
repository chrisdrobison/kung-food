namespace KungFood.FoodWeights;

/// <summary>The text of the weights file and the report of the run that made it.</summary>
public sealed record WeightsResult(string Json, WeightsReport Report);
