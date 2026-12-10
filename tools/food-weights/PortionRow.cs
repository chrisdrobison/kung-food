namespace KungFood.FoodWeights;

/// <summary>One row of USDA <c>food_portion.csv</c> for a mapped food, in the order the file gives them.</summary>
public sealed record PortionRow(int Id, int Sequence, string Amount, string Modifier, string Grams);
