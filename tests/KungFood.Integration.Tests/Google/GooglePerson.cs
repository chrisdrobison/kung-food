namespace KungFood.Integration.Tests.Google;

/// <summary>Someone who can sign in at the stand-in provider, and what it will say about them.</summary>
public sealed record GooglePerson(
    string Id,
    string Subject,
    string Email,
    bool EmailVerified,
    string Name
);
