using FluentResults;

namespace KungFood.Application.AccessTokens;

public sealed class AccessTokenNameInvalid()
    : Error("an access token needs a name of 1 to 60 characters with no control characters");
