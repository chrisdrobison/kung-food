using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An eater's verdict on an entry.</summary>
/// <param name="EaterId">The eater's id: a member's account id or the id of an eater with no login. It must be in the household, unless the entry being changed already holds a verdict for it.</param>
/// <param name="Verdict">What the eater thought.</param>
/// <param name="Note">A short note, at most 200 characters. Omitted or blank means none.</param>
public sealed record CookLogVerdictRequest(
    Guid EaterId,
    CookLogVerdictKind Verdict,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
