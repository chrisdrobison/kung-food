namespace KungFood.Contracts;

/// <summary>The recipe an import read from its page, for a person to review. Whatever the page did not give is null or empty.</summary>
/// <param name="Title">The recipe's name.</param>
/// <param name="IngredientGroups">The ingredient groups in order.</param>
/// <param name="StepGroups">The step groups in order.</param>
/// <param name="Notes">Tips the page gives beside its steps.</param>
/// <param name="Yield">What the recipe makes, as the page wrote it, such as "6 servings".</param>
/// <param name="PrepTimeSeconds">Preparation time in seconds.</param>
/// <param name="CookTimeSeconds">Cooking time in seconds.</param>
/// <param name="TotalTimeSeconds">Total time in seconds.</param>
/// <param name="ImageUrl">The page's image address. The image is not fetched.</param>
/// <param name="Author">Who the page says wrote the recipe.</param>
/// <param name="SourceUrl">The page's own address for the recipe: its canonical link, else the address it was read from.</param>
/// <param name="Method">Which structured data the draft was read from.</param>
/// <param name="Completeness">Which parts the page gave.</param>
/// <param name="AiFilled">Which parts a model copied from the page's readable text because the page's recipe data lacked them.</param>
/// <param name="Unsplit">True when pasted text could not be split into ingredients and steps. The text after the title line is then the only step, for the member to sort by hand.</param>
/// <param name="NeedsAiReview">True when anything in the draft, a part or a line, came from a model. Saving it then needs the member's confirmation (<c>aiReviewed</c>).</param>
/// <param name="ParsedYield">The page's yield read by code into an amount and words, for the review editor to start from. Absent when the page gave none, or the text was too long to keep. Without an amount it is the page's words only.</param>
/// <param name="PrepMinutes">The prep time in whole minutes, rounded up from the seconds. Absent when none or more than a week.</param>
/// <param name="CookMinutes">The cook time in whole minutes, rounded up from the seconds. Absent when none or more than a week.</param>
/// <param name="TotalMinutes">The total time in whole minutes, rounded up from the seconds. Absent when none or more than a week.</param>
/// <param name="SuggestedTags">Tags the page's own keywords, category and cuisine offer (at most 10, each up to 40 characters, none repeated), read by code. The review editor starts with them as ordinary tags the member can remove. Empty for pasted text and files.</param>
public sealed record ImportDraftDetail(
    string? Title,
    IReadOnlyList<ImportDraftIngredientGroupDetail> IngredientGroups,
    IReadOnlyList<ImportDraftStepGroupDetail> StepGroups,
    IReadOnlyList<string> Notes,
    string? Yield,
    long? PrepTimeSeconds,
    long? CookTimeSeconds,
    long? TotalTimeSeconds,
    string? ImageUrl,
    string? Author,
    string? SourceUrl,
    ImportDraftMethod Method,
    ImportDraftCompletenessDetail Completeness,
    ImportDraftAiPartsDetail AiFilled,
    bool NeedsAiReview,
    bool Unsplit = false,
    YieldDetail? ParsedYield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    IReadOnlyList<string>? SuggestedTags = null
);
