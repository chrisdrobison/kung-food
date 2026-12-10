using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One time a recipe was cooked.</summary>
/// <param name="Id">The entry's id.</param>
/// <param name="CookedOn">The calendar date it was cooked on, <c>yyyy-MM-dd</c>.</param>
/// <param name="Scale">The factor the recipe was scaled by, exact.</param>
/// <param name="RecordedBy">The account id of the member who recorded it.</param>
/// <param name="RecordedAt">When it was recorded.</param>
/// <param name="Verdicts">The verdicts given, by eater name. An eater with no verdict has none here.</param>
/// <param name="Note">The entry's note. Absent when none.</param>
public sealed record CookLogEntryDetail(
    Guid Id,
    DateOnly CookedOn,
    Fraction Scale,
    Guid RecordedBy,
    DateTimeOffset RecordedAt,
    IReadOnlyList<CookLogVerdictDetail> Verdicts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
