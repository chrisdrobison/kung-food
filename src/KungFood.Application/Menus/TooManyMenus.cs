using FluentResults;

namespace KungFood.Application.Menus;

public sealed class TooManyMenus(int limit) : Error("the household has the most menus it may")
{
    public int Limit { get; } = limit;
}
