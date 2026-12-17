using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A household that reads a cookbook, or a link to it that has not been used.</summary>
/// <param name="Id">The share's id, used to stop it.</param>
/// <param name="CreatedAt">When the link was made.</param>
/// <param name="Role">What the household that reads the cookbook, or that takes the link, may do.</param>
/// <param name="HouseholdName">The name of the household that reads the cookbook. Absent for a link not used yet.</param>
/// <param name="AcceptedAt">When the household added the cookbook. Absent for a link not used yet.</param>
/// <param name="ExpiresAt">When the link stops working. Absent once a household has used it.</param>
public sealed record CookbookShareItem(
    Guid Id,
    DateTimeOffset CreatedAt,
    CookbookShareRole Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? HouseholdName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? AcceptedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? ExpiresAt = null
);
