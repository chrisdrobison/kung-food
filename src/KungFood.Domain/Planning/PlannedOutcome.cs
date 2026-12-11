namespace KungFood.Domain.Planning;

/// <summary>How a planned recipe meal went. Every other meal has none.</summary>
public enum PlannedOutcome
{
    /// <summary>Nothing is recorded for it.</summary>
    None,

    /// <summary>A cook log entry answers it.</summary>
    Cooked,

    /// <summary>The member said it was not cooked.</summary>
    Skipped,
}
