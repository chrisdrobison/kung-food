using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A new role for a share.</summary>
/// <param name="Role">What the household that reads the cookbook may do from its next request: `Viewer`, `Commenter` or `Editor`.</param>
public sealed record ChangedCookbookShare([property: JsonRequired] CookbookShareRole Role);
