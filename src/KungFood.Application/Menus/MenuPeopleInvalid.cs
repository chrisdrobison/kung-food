using FluentResults;

namespace KungFood.Application.Menus;

/// <summary>The people a menu is for are given and are not from 1 to the limit.</summary>
public sealed class MenuPeopleInvalid(int limit) : Error("the number of people is not valid")
{
    public int Limit { get; } = limit;
}
