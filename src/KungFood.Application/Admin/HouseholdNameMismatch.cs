using FluentResults;

namespace KungFood.Application.Admin;

public sealed class HouseholdNameMismatch() : Error("the name is not the household's name");
