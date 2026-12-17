using System.Text.Json.Serialization;

namespace KungFood.Web.Mcp.Outputs;

/// <param name="Section">The name of the section the recipe is in. Absent when it is in none.</param>
internal sealed record CookbookRecipeOutput(
    Guid Id,
    string Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Section = null
);
