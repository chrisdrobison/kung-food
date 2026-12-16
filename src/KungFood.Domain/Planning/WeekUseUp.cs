namespace KungFood.Domain.Planning;

/// <summary>The foods to use up this week and the week points each earns the first meal that uses it in time.</summary>
public sealed record WeekUseUp(IReadOnlyList<FoodToUseUp> Foods, int PointsEach)
{
    public static readonly WeekUseUp None = new([], 0);
}
