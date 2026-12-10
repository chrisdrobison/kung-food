using FluentResults;

namespace KungFood.Application.Shopping;

public sealed class RecipeNotOnShoppingList()
    : Error("no item on the household's shopping list is for that recipe");
