using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record ShoppingChangeEntry(
    [property: Description("add, check, uncheck or remove.")] ShoppingChangeAction Action,
    [property: Description(
        "For add: the item as a member would type it, such as \"2 litres milk\". Leave out for the other actions."
    )]
        string? Text = null,
    [property: Description(
        "For check, uncheck and remove: the item's id, as get_shopping_list gives it. Leave out for add."
    )]
        string? Id = null
);
