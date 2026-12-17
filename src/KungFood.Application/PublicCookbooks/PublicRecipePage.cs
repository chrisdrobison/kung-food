using KungFood.Domain.Recipes;

namespace KungFood.Application.PublicCookbooks;

/// <summary>What a public recipe page shows: the recipe as <c>SharedRecipe</c> allows, and its schema.org JSON-LD without our extension.</summary>
public sealed record PublicRecipePage(string CookbookName, Recipe Recipe, string JsonLd);
