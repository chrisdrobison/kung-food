using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookDescriptionTooLong(int limit) : Error("the description is too long")
{
    public int Limit { get; } = limit;
}
