namespace KungFood.Contracts;

/// <summary>An import as the queue of unfinished imports lists it, or as a document's chosen recipes list it.</summary>
/// <param name="Id">The import's id.</param>
/// <param name="Kind">Whether the import is of a web address, of pasted text or of an uploaded file.</param>
/// <param name="State">Where the import stands.</param>
/// <param name="Name">What to call it: the draft's title, else the title found in the document, else the file name, else the address, else "Pasted text".</param>
/// <param name="StartedAt">When it was started.</param>
/// <param name="Failure">Why it failed. Present only when the state is failed.</param>
/// <param name="ParentId">The import of the document this recipe was chosen from. Null unless the import is a chosen recipe.</param>
/// <param name="PartIndex">The recipe's place in the document it was chosen from. Null unless the import is a chosen recipe.</param>
/// <param name="RecipeId">The recipe saved from the import. Present only when the state is saved.</param>
public sealed record ImportListItem(
    Guid Id,
    ImportSourceKind Kind,
    ImportState State,
    string Name,
    DateTimeOffset StartedAt,
    ImportFailureDetail? Failure,
    Guid? ParentId,
    int? PartIndex,
    Guid? RecipeId
);
