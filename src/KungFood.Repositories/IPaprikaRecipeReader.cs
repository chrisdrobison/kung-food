using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Reads the recipes of a Paprika export within <see cref="PaprikaRules"/>. Never throws: an entry that is not a recipe is skipped and
/// named, a bad file is a failure.
/// </summary>
public interface IPaprikaRecipeReader
{
    PaprikaFileOutcome Read(byte[] content, bool withPhotos);
}
