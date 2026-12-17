using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookSectionsFull(int limit)
    : Error("the cookbook has as many sections as it may")
{
    public int Limit { get; } = limit;
}
