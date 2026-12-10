namespace KungFood.Domain.CookLog;

/// <summary>What an eater thought of a recipe on one day it was cooked. No verdict is the absence of one, never a value.</summary>
public enum Verdict
{
    Loved,
    Liked,
    Tolerated,
    Refused,
}
