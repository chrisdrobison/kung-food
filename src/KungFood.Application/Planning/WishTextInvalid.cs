using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The wish text is blank or longer than <paramref name="Limit"/> characters.</summary>
public sealed class WishTextInvalid(int limit) : Error("the wishes are blank or too long")
{
    public int Limit { get; } = limit;
}
