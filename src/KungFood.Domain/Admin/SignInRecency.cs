namespace KungFood.Domain.Admin;

/// <summary>Whether a sign-in is recent enough for an action that asks the person to prove it is them. A sign-in whose time is unknown is not recent.</summary>
public static class SignInRecency
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    public static bool IsRecent(DateTimeOffset? signedInAt, DateTimeOffset now) =>
        signedInAt is { } at && now - at <= Window;
}
