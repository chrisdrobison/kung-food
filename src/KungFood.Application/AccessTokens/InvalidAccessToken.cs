using FluentResults;

namespace KungFood.Application.AccessTokens;

/// <summary>Missing, malformed, unknown, revoked, or of a member who has left: all one refusal, so a token cannot be probed.</summary>
public sealed class InvalidAccessToken() : Error("the access token is not valid");
