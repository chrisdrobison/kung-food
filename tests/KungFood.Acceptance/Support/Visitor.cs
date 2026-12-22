namespace KungFood.Acceptance.Support;

/// <summary>The scenario's person, with an email address no one else has.</summary>
public sealed class Visitor
{
    public string Email { get; } = $"cook-{Guid.NewGuid():N}@example.com";

    public string GoogleEmail { get; } = $"google-{Guid.NewGuid():N}@example.com";

    public string Password { get; } = $"pw-{Guid.NewGuid():N}";

    public string NewPassword { get; } = $"new-{Guid.NewGuid():N}";

    public string Name { get; set; } = "";
}
