using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>Leftovers were asked for of a meal that is not a recipe meal: eating out, or leftovers themselves.</summary>
public sealed class LeftoversSourceInvalid() : Error("leftovers can only be of a recipe meal");
