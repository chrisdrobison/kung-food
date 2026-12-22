using FluentResults;

namespace KungFood.Application.AccessTokens;

/// <summary>Refuses a token that is missing, malformed, unknown, revoked or of a departed member.</summary>
public sealed class InvalidAccessToken() : Error("the access token is not valid");
