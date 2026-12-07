using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A diet or avoidance an eater keeps.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DietaryFlag
{
    /// <summary>No meat or fish.</summary>
    Vegetarian,

    /// <summary>No animal products.</summary>
    Vegan,

    /// <summary>Fish but no other meat.</summary>
    Pescatarian,

    /// <summary>No gluten.</summary>
    GlutenFree,

    /// <summary>No dairy.</summary>
    DairyFree,

    /// <summary>No eggs.</summary>
    EggFree,

    /// <summary>No tree nuts.</summary>
    NutFree,

    /// <summary>No peanuts.</summary>
    PeanutFree,

    /// <summary>No soy.</summary>
    SoyFree,

    /// <summary>No shellfish.</summary>
    ShellfishFree,

    /// <summary>Halal.</summary>
    Halal,

    /// <summary>Kosher.</summary>
    Kosher,
}
