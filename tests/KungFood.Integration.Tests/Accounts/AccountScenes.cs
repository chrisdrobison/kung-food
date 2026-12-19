using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Accounts;

// What the account tests do over and over, each through the bus. Every address and name is new, since the tests share one database.
internal static class AccountScenes
{
    public static string NewEmail(string name = "sam") => $"{name}-{Guid.NewGuid():N}@example.test";

    public static string NewSubject() => $"sub-{Guid.NewGuid():N}";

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
            SamplePasskey.With(credentialId ?? SamplePasskey.NewCredentialId())
        );

    public static async Task<Guid> Registered(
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
