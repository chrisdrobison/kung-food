using FluentResults;

namespace KungFood.Application.AccessTokens;

public sealed class NoSuchAccessToken() : Error("the caller has no such access token");
