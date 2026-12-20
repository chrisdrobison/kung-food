namespace KungFood.Contracts;

/// <summary>A sign-up invite just made.</summary>
/// <param name="Id">The invite's id.</param>
/// <param name="Token">The token for the link <c>/register#&lt;token&gt;</c>. Shown once; it is not kept.</param>
/// <param name="ExpiresAt">When it stops working.</param>
/// <param name="Emailed">Whether the link was emailed. False when it was not asked for, and when the email failed.</param>
public sealed record CreatedSignUpInvite(
    Guid Id,
    string Token,
    DateTimeOffset ExpiresAt,
    bool Emailed
);
