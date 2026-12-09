namespace KungFood.Contracts;

/// <summary>What a member asks when undoing an import.</summary>
/// <param name="ConfirmLosingEdits">True when the member has been told that edits made to the recipe since the import will be lost. A recipe edited since the import is not removed without it.</param>
public sealed record ImportUndo(bool ConfirmLosingEdits);
