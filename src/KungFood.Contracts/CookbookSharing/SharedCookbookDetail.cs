using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A cookbook of another household with its recipes as they are now.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="HouseholdName">The name of the household that has it.</param>
/// <param name="Role">What the household may do with it: `Viewer` reads, `Commenter` also comments on its recipes, `Editor` also changes its recipes and their order and takes recipes out.</param>
/// <param name="Recipes">Its recipes in the cookbook's own order. They carry no tags and no last cooked date.</param>
/// <param name="Sections">Its sections in order, empty ones too: an editor needs them to set the order. A recipe that is in none of them is in no section.</param>
/// <param name="Colour">Its colour.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
/// <param name="Cover">Its picture. Absent when it holds no recipe.</param>
public sealed record SharedCookbookDetail(
    Guid Id,
    string Name,
    string HouseholdName,
    CookbookShareRole Role,
    IReadOnlyList<RecipeListItem> Recipes,
    IReadOnlyList<CookbookSectionItem> Sections,
    CookbookColour Colour,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        CookbookCoverDetail? Cover = null
);
