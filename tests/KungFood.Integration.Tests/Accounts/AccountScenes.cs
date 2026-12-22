using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>Account steps the tests share, through the bus, with new emails and names.</summary>
internal static class AccountScenes
{
    public static string CreateEmail(string name = "sam") =>
        $"{name}-{Guid.NewGuid():N}@example.test";

    public static string CreateSubject() => $"sub-{Guid.NewGuid():N}";

    public static RegisterAccount Register(
        Guid id,
        string email,
        string displayName = "Sam",
        byte[]? credentialId = null
    ) =>
        new(
            id,
            email,
            displayName,
            SamplePasskey.With(credentialId ?? SamplePasskey.CreateCredentialId())
        );

    public static async Task<Guid> RegisterAccountAsync(
        this UseCaseSystem app,
        string email,
        string displayName = "Sam"
    )
    {
        var id = Guid.NewGuid();
        await app.Send<Result>(Register(id, email, displayName));
        return id;
    }
}
