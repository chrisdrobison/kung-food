using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What the household that reads a shared cookbook may do with it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CookbookShareRole
{
    /// <summary>Read the cookbook and its recipes.</summary>
    Viewer,

    /// <summary>Also comment on its recipes, not change them.</summary>
    Commenter,

    /// <summary>Also change its recipes and their order, and take recipes out of it. Comments too.</summary>
    Editor,
}
