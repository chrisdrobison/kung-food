using FluentResults;

namespace KungFood.Application.Foods;

public sealed class NoSuchFood() : Error("the catalogue has no food with that id");
