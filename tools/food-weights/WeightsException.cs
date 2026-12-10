namespace KungFood.FoodWeights;

/// <summary>The USDA files or the mapping cannot be trusted: a mapped id is missing, a description changed, an id is not a catalogue food.</summary>
public sealed class WeightsException(string message) : Exception(message);
