namespace KungFood.Domain.Eaters;

/// <summary>A diet or avoidance an eater keeps, which the planner treats as a hard constraint.</summary>
public enum DietaryFlag
{
    Vegetarian,
    Vegan,
    Pescatarian,
    GlutenFree,
    DairyFree,
    EggFree,
    NutFree,
    PeanutFree,
    SoyFree,
    ShellfishFree,
    Halal,
    Kosher,
}
