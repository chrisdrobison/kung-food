using FluentResults;

namespace KungFood.Application.Eaters;

public sealed class EaterNameMissing() : Error("an eater was given an empty name");
