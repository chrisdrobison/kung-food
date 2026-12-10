using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An eater's newest verdict on a recipe.</summary>
/// <param name="EaterId">The eater's id.</param>
/// <param name="EaterName">The name the eater had when the verdict was given.</param>
/// <param name="Verdict">What the eater thought.</param>
/// <param name="CookedOn">The date of the entry that holds this verdict.</param>
/// <param name="Note">The verdict's note. Absent when none.</param>
public sealed record CookLogLatestVerdictDetail(
    Guid EaterId,
    string EaterName,
    CookLogVerdictKind Verdict,
    DateOnly CookedOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
