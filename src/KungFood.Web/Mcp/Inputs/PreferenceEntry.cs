using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record PreferenceEntry(
    [property: Description(
        "nights (between min and max of the week's meals are of the meal kind), day (that day's pick is of the kind), use-food (prefer recipes with the food) or avoid-food (never propose a recipe with the food). Give only the fields the kind uses."
    )]
        string Kind,
    [property: Description("For nights and day: give exactly one of tag, group or meatless true.")]
        PreferenceMealEntry? Meal = null,
    [property: Description(
        "For nights: the fewest meals of the kind in the week, 0 to 7 (0 when left out). Planned meals and kept picks count."
    )]
        int? Min = null,
    [property: Description(
        "For nights: the most meals of the kind in the week, at least min and at most 7. Leave out for no limit."
    )]
        int? Max = null,
    [property: Description(
        "For day: the day, yyyy-MM-dd; one of the days being proposed for, without a locked pick."
    )]
        string? Day = null,
    [property: Description("For use-food and avoid-food: a catalogue food id, such as spinach.")]
        string? FoodId = null
);
