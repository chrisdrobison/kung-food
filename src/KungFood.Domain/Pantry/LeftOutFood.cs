namespace KungFood.Domain.Pantry;

/// <summary>A food on hand that was kept off a week's shopping list; <paramref name="Low"/> when no stock of it is have.</summary>
public sealed record LeftOutFood(string Name, bool Low);
