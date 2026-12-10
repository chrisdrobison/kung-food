using KungFood.Domain.Households;

namespace KungFood.Application.Export;

/// <summary>Reads one recipe of the caller's household as a schema.org JSON-LD file to download.</summary>
public sealed record ExportRecipe(Caller Caller, Guid RecipeId) : IHouseholdScoped;
