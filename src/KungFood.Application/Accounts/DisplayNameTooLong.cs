using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class DisplayNameTooLong(int limit)
    : Error($"an account was started with a display name longer than {limit} characters")
{
    public int Limit { get; } = limit;
}
