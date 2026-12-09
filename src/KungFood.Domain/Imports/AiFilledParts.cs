namespace KungFood.Domain.Imports;

/// <summary>Which parts of a draft: the title, the ingredients as a whole and the steps as a whole. Used for what is missing and for what a model filled in from the page text.</summary>
public sealed record AiFilledParts(bool Title, bool Ingredients, bool Steps)
{
    public static readonly AiFilledParts None = new(false, false, false);

    public bool Any => Title || Ingredients || Steps;
}
