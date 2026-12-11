namespace KungFood.Domain.Planning;

/// <summary>Why a plan's leftovers are not valid.</summary>
public enum LeftoversProblem
{
    /// <summary>A leftovers meal is of a meal the plan does not have.</summary>
    SourceMissing,

    /// <summary>A leftovers meal is of a meal that is not a recipe meal.</summary>
    SourceNotRecipe,

    /// <summary>A leftovers meal is not on a later day, or later in the same day, than its source.</summary>
    BeforeSource,
}
