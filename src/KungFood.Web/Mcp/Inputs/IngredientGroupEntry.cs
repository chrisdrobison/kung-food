using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record IngredientGroupEntry(
    [property: Description(
        "The group's heading, such as \"For the sauce\". Leave out for lines under no heading."
    )]
        string? Name,
    [property: Description(
        "The ingredient lines, each as a cook would write it, such as \"2 cups flour, sifted\" or \"1 onion, diced\". "
            + "Send the amount as written; the server reads the amount, unit and food. Never convert or work out amounts."
    )]
        IReadOnlyList<string> Lines
);
