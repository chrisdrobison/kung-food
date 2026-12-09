using FluentResults;

namespace KungFood.Application.Imports;

/// <summary>The recipe was edited <paramref name="Edits"/> times since it was saved from the import, and the undo was not confirmed.</summary>
public sealed class ImportHasEdits(int edits)
    : Error("the recipe was edited after the import and the undo was not confirmed")
{
    public int Edits { get; } = edits;
}
