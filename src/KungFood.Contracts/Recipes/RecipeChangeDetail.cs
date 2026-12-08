namespace KungFood.Contracts;

/// <summary>
/// One difference between two versions of a recipe. <paramref name="Kind"/> says which of the other members are set;
/// the rest are null. Quantities are exact fractions, never rounded.
/// </summary>
/// <param name="Kind">What changed.</param>
/// <param name="Title">The title now, for a title change.</param>
/// <param name="PreviousTitle">The title before, for a title change.</param>
/// <param name="GroupId">The group the change is about, or for a line or step the group it is in now.</param>
/// <param name="GroupName">That group's name; null for an unnamed group.</param>
/// <param name="PreviousGroupName">The group's name before a rename, or the name of the group a line or step moved out of.</param>
/// <param name="Line">The ingredient line, as it is now (or as it was, for a removed line).</param>
/// <param name="PreviousLine">The ingredient line before a change to it.</param>
/// <param name="Step">The step, as it is now (or as it was, for a removed step).</param>
/// <param name="PreviousStep">The step before a text change.</param>
/// <param name="Part">The list that was reordered.</param>
public sealed record RecipeChangeDetail(
    RecipeChangeKind Kind,
    string? Title,
    string? PreviousTitle,
    Guid? GroupId,
    string? GroupName,
    string? PreviousGroupName,
    IngredientLineDetail? Line,
    IngredientLineDetail? PreviousLine,
    StepDetail? Step,
    StepDetail? PreviousStep,
    RecipePartKind? Part
);
