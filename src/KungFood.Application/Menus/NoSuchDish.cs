using FluentResults;

namespace KungFood.Application.Menus;

public sealed class NoSuchDish() : Error("the menu has no dish with that id");
