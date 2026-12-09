namespace KungFood.Domain.Imports;

/// <summary>Why a recipe in the library is reported as a duplicate of an import.</summary>
public enum DuplicateReason
{
    /// <summary>The recipe was imported from the same page, whatever tracking parameters or host spelling the address had.</summary>
    SameSource,

    /// <summary>The recipe has nearly the same title and nearly the same foods.</summary>
    SimilarContent,
}
