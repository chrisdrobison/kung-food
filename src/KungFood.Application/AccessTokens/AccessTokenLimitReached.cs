using FluentResults;

namespace KungFood.Application.AccessTokens;

public sealed class AccessTokenLimitReached()
    : Error("a member has at most 10 access tokens in a household");
