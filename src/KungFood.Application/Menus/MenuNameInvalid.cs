using FluentResults;

namespace KungFood.Application.Menus;

/// <summary>The name is blank, or over the limit once trimmed.</summary>
public sealed class MenuNameInvalid(int limit) : Error("the menu's name is not valid")
{
    public int Limit { get; } = limit;
}
