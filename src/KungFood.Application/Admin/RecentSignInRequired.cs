using FluentResults;

namespace KungFood.Application.Admin;

public sealed class RecentSignInRequired() : Error("the sign-in is not recent enough");
