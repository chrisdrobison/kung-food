using FluentResults;

namespace KungFood.Application.AccessTokens;

public sealed class AccessTokenPermissionMissing()
    : Error("this access token was not given the permission for that");
