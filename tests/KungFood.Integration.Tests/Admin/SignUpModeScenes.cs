using FluentResults;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Admin;

internal static class SignUpModeScenes
{
    public static async Task SetSignUpModeAsync(
        this UseCaseSystem app,
        SignUpMode mode,
        Guid? admin = null
    ) => await app.Send<Result>(new SetSignUpMode(admin ?? Guid.NewGuid(), mode));
}
