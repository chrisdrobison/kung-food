namespace KungFood.Domain.Planning;

/// <summary>How much a week's proposal leans on what the pantry has ([ADR 0083](../../../doc/decisions/0083-pantry-first-suggestions.md)).</summary>
public enum PantryFirst
{
    Off,
    Some,
    Most,
}
