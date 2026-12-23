namespace KungFood.Contracts;

/// <summary>What a recipe's cook log comes to. A recipe never cooked has none.</summary>
/// <param name="LastCookedOn">The newest date cooked, <c>yyyy-MM-dd</c>.</param>
/// <param name="TimesCooked">How many entries the recipe has.</param>
/// <param name="Verdicts">Each eater's latest verdict (by date cooked, then by when it was recorded), by eater name.</param>
/// <param name="LastNote">The note of the newest cook that has one; null when no cook has a note.</param>
public sealed record CookLogSummaryDetail(
    DateOnly LastCookedOn,
    int TimesCooked,
    IReadOnlyList<CookLogLatestVerdictDetail> Verdicts,
    LastCookNoteDetail? LastNote = null
);
