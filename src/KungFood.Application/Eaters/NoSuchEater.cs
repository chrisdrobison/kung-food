using FluentResults;

namespace KungFood.Application.Eaters;

public sealed class NoSuchEater() : Error("no eater with that id eats in the household");
