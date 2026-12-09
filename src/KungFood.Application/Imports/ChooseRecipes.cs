using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Starts an import of each chosen recipe (by its index in the list of recipes found) in a document that is waiting for a choice. With `Whole`, instead imports the whole text as one recipe (place -1) and no indexes may be given. A recipe chosen before is answered with its existing import.</summary>
public sealed record ChooseRecipes(
    Caller Caller,
    Guid ImportId,
    IReadOnlyList<int> Indexes,
    bool Whole = false
) : IHouseholdScoped;
