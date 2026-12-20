using FluentResults;

namespace KungFood.Application.Menus;

public sealed class NoSuchMenu() : Error("the household has no menu with that id");
