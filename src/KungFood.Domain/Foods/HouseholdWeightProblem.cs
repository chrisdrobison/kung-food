namespace KungFood.Domain.Foods;

/// <summary>Why a household's weight for a food is refused.</summary>
public enum HouseholdWeightProblem
{
    MeasureUnknown,
    PreparationUnknown,
    OutOfRange,
}
