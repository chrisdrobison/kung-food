using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Asks a model, once, what on hand could stand in for the foods one recipe has to buy. Nothing is kept but the household's model
/// usage. The answer is the suggestions that passed the guards, by line; it is empty, with no model asked, when no line is to buy or no
/// food is left to suggest.
/// </summary>
public sealed record SuggestRecipeSubstitutes(Caller Caller, Guid RecipeId) : IHouseholdScoped;
