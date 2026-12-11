namespace KungFood.Domain.Planning;

public enum SkipProblem
{
    /// <summary>Only a recipe meal can be skipped.</summary>
    NotRecipeMeal,

    /// <summary>The meal's day is after the day the caller said it is.</summary>
    Future,
}
