using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>An eater of the pick's meal is allergic to a food in its recipe, as far as the catalogue recognises the recipe's lines.</summary>
public sealed class PickHasAllergyConflict(CheckedMeal meal)
    : Error("the meal has an allergy conflict")
{
    public CheckedMeal Meal { get; } = meal;
}
