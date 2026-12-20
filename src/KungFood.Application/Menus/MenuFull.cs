using FluentResults;

namespace KungFood.Application.Menus;

public sealed class MenuFull(int limit) : Error("the menu has the most dishes it may")
{
    public int Limit { get; } = limit;
}
