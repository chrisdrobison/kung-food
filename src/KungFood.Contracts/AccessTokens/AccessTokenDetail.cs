using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An access token a member made. It never carries the secret.</summary>
/// <param name="Id">The token's id, used to revoke it.</param>
/// <param name="Name">What the member called it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="Permission">What it may do besides reading.</param>
/// <param name="LastUsedAt">When it was last used, to within a minute. Absent until it is first used.</param>
public sealed record AccessTokenDetail(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    AccessTokenPermission Permission,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? LastUsedAt = null
);
