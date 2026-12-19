namespace KungFood.DataSources.Postgres.Accounts;

public sealed class Account
{
    public Guid Id { get; set; }

    public string Email { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public DateTimeOffset? CreatedAt { get; set; }

    public DateTimeOffset? LastSignInAt { get; set; }

    public DateTimeOffset? DisabledAt { get; set; }

    public List<Passkey> Passkeys { get; set; } = [];

    public List<ExternalLogin> ExternalLogins { get; set; } = [];
}
