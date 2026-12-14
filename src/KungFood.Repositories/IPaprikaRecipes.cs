using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Reads the recipes of a Paprika export, a zip of gzipped JSON entries. It does no I/O beyond the bytes it is given, counts the bytes
/// that really come out of every entry against <see cref="PaprikaRules"/> and never throws: a file it must refuse is a failure, an entry
/// that is not a recipe is skipped and named, and the rest are read. <paramref name="withPhotos"/> false leaves the photos out.
/// </summary>
public interface IPaprikaRecipes
{
    PaprikaFileOutcome Read(byte[] content, bool withPhotos);
}
