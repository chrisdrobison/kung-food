namespace KungFood.Web.Mcp.Outputs;

/// <param name="ImportId">The import the member reviews in the app.</param>
/// <param name="State">drafted, needsChoice, failed or reading (still queued or fetched when the wait ended); saved or discarded if the member already acted.</param>
/// <param name="ReviewUrl">The app's import page for it.</param>
/// <param name="Next">What to tell the member.</param>
/// <param name="Title">Drafted only: the draft's title.</param>
/// <param name="Yield">Drafted only: what the draft says it makes.</param>
/// <param name="IngredientGroups">Drafted only: the draft's ingredient groups.</param>
/// <param name="StepGroups">Drafted only: the draft's step groups.</param>
/// <param name="UnsureLines">Drafted only: the ingredient lines the parser could not read.</param>
/// <param name="ModelFilled">Drafted only: true when a model filled any part of the draft, which the member must confirm in the app.</param>
/// <param name="Resembles">Drafted only: the strongest recipe the household already has that the draft looks like; null when none.</param>
/// <param name="Found">needsChoice only: the titles found, in order.</param>
/// <param name="Failure">failed only: why, in words.</param>
internal sealed record ImportedRecipeOutput(
    Guid ImportId,
    string State,
    string ReviewUrl,
    string Next,
    string? Title,
    string? Yield,
    IReadOnlyList<ImportIngredientGroupOutput>? IngredientGroups,
    IReadOnlyList<ImportStepGroupOutput>? StepGroups,
    IReadOnlyList<UnsureLineOutput>? UnsureLines,
    bool? ModelFilled,
    SimilarRecipeOutput? Resembles,
    IReadOnlyList<string>? Found,
    string? Failure
);
