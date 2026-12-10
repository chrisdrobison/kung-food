namespace KungFood.Domain.Foods;

/// <summary>Where a food portion's weight comes from.</summary>
public enum PortionSource
{
    /// <summary>USDA FoodData Central, SR Legacy: public-domain averages, read by the food-weights tool.</summary>
    Usda,
}
