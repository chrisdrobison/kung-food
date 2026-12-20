using FluentResults;

namespace KungFood.Application.Menus;

public sealed class RecipeAlreadyOnMenu() : Error("the recipe is already on the menu");
