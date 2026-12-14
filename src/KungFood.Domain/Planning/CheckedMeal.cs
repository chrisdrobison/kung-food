namespace KungFood.Domain.Planning;

/// <summary>One meal of a checked plan, at its place <paramref name="Index"/> (from 0, as given), with every fault found.</summary>
public sealed record CheckedMeal(
    int Index,
    PlanCheckMeal Meal,
    string Title,
    IReadOnlyList<PlanFault> Faults
)
{
    public bool Blocked => Faults.Any(f => f.Blocking);
}
