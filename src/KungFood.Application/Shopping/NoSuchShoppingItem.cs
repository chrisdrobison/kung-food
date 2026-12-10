using FluentResults;

namespace KungFood.Application.Shopping;

public sealed class NoSuchShoppingItem()
    : Error("the household's shopping list has no item with that id");
