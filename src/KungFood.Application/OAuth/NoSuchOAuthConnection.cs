using FluentResults;

namespace KungFood.Application.OAuth;

public sealed class NoSuchOAuthConnection() : Error("the account has no such OAuth connection");
