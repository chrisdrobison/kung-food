using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>The tags in use on the caller's household's recipes, with how many recipes have each, most used first.</summary>
public sealed record ListRecipeTags(Caller Caller) : IHouseholdScoped;
