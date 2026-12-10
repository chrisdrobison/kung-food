namespace KungFood.FoodWeights;

/// <summary>A catalogue food and the USDA food it is mapped to, with the USDA description copied from <c>food.csv</c> so a person can review it.</summary>
public sealed record FoodMapping(string FoodId, int FdcId, string Description);
