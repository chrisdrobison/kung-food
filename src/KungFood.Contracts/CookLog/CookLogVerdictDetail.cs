using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An eater's verdict on one entry.</summary>
/// <param name="EaterId">The eater's id.</param>
/// <param name="EaterName">The name the eater had when the verdict was given.</param>
/// <param name="Verdict">What the eater thought.</param>
/// <param name="Note">The verdict's note. Absent when none.</param>
public sealed record CookLogVerdictDetail(
    Guid EaterId,
    string EaterName,
    CookLogVerdictKind Verdict,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
