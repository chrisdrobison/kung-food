using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A new link to a cookbook.</summary>
/// <param name="Role">What the household that takes the link may do: `Viewer` to read, `Commenter` to also comment on its recipes, `Editor` to also change its recipes and their order and take recipes out.</param>
public sealed record NewCookbookShare([property: JsonRequired] CookbookShareRole Role);
