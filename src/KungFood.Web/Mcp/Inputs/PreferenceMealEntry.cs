using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record PreferenceMealEntry(
    [property: Description("A recipe tag of the household, in any case, such as soup.")]
        string? Tag = null,
    [property: Description(
        "A protein group of the recipe's recognised ingredient lines: Meat, Poultry, Seafood, Legume or Egg."
    )]
        string? Group = null,
    [property: Description(
        "True for a recipe whose recognised lines have no meat, poultry or seafood."
    )]
        bool? Meatless = null
);
