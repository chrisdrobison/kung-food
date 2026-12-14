using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record DayLimitEntry(
    [property: Description("The day this limit is for, yyyy-MM-dd.")] string Day,
    [property: Description("The most minutes a recipe may take that day, 5 to 600.")] int Minutes
);
