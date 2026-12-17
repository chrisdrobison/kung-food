using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What happened to a recipe in a cookbook.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CookbookActivityKind
{
    /// <summary>The recipe was put in the cookbook.</summary>
    Added,

    /// <summary>The recipe was saved again.</summary>
    Changed,

    /// <summary>Someone commented on the recipe.</summary>
    Commented,
}
