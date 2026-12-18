namespace KungFood.Acceptance.Support;

// The person in the scenario. The system is shared, so each person gets an address no one else has.
public sealed class Visitor
{
    public string Email { get; } = $"cook-{Guid.NewGuid():N}@example.com";

    public string GoogleEmail { get; } = $"google-{Guid.NewGuid():N}@example.com";

    public string Password { get; } = $"pw-{Guid.NewGuid():N}";

    public string NewPassword { get; } = $"new-{Guid.NewGuid():N}";

    public string Name { get; set; } = "";
}
