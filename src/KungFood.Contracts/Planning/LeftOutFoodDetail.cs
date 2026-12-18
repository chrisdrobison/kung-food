namespace KungFood.Contracts;

/// <summary>A food on hand that was kept off the shopping list.</summary>
/// <param name="Name">The food's name in the catalogue.</param>
/// <param name="Low">True when no stock of it is have: every stock that is not out is low.</param>
public sealed record LeftOutFoodDetail(string Name, bool Low);
