namespace KungFood.Domain.CookbookActivity;

/// <summary>An entry as the caller reads it, with the person's and household's name now (null when gone) and whether it is new for them.</summary>
public sealed record CookbookActivityEntryView(
    CookbookHappening Entry,
    string? PersonName,
    string? HouseholdName,
    bool IsNew
);
