using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookFull(int limit) : Error("the cookbook holds as many recipes as it may")
{
    public int Limit { get; } = limit;
}
