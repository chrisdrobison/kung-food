using System.Numerics;
using KungFood.Domain.Planning;

namespace KungFood.DataSources.Postgres.Planning;

/// <summary>
/// A meal on a day of a week plan, in place from 0 in its day. The recipe is not a foreign key: the meal outlives the recipe and keeps its title.
/// The scale is an exact fraction. <see cref="EaterIds"/> are not foreign keys either: an eater who leaves the household just stops showing.
/// </summary>
public sealed class PlannedMeal
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public DateOnly Monday { get; set; }

    public DateOnly Day { get; set; }

    public int Position { get; set; }

    public PlannedMealKind Kind { get; set; }

    public Guid? RecipeId { get; set; }

    public string? RecipeTitle { get; set; }

    public BigInteger ScaleNumerator { get; set; }

    public BigInteger ScaleDenominator { get; set; }

    public Guid[] EaterIds { get; set; } = [];

    public string? Note { get; set; }

    /// <summary>For leftovers, the id of the recipe meal of the same week they are of, when one is named. Not a foreign key: a change rewrites the whole week.</summary>
    public Guid? LeftoversOf { get; set; }

    /// <summary>For a custom meal, what the member typed.</summary>
    public string? CustomTitle { get; set; }

    /// <summary>When the member said the recipe meal was not cooked.</summary>
    public DateTimeOffset? SkippedAt { get; set; }

    /// <summary>The scale the meal was last put on the shopping list at; both parts null when it never was.</summary>
    public BigInteger? ShoppedScaleNumerator { get; set; }

    public BigInteger? ShoppedScaleDenominator { get; set; }
}
