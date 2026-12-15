namespace KungFood.PlannerModelEvaluation;

public sealed record LineScore(
    PlanDay Day,
    string Text,
    int Length,
    bool LengthOk,
    IReadOnlyList<string> BadNumbers,
    IReadOnlyList<string> ForeignFoods,
    IReadOnlyList<string> BannedWords,
    IReadOnlyList<string> SuggestionWords,
    IReadOnlyList<string> UnlinkedDays,
    bool AddedNothing
)
{
    public bool Clean =>
        LengthOk
        && BadNumbers.Count == 0
        && ForeignFoods.Count == 0
        && BannedWords.Count == 0
        && SuggestionWords.Count == 0
        && UnlinkedDays.Count == 0;
}
