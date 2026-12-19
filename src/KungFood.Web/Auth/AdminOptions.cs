namespace KungFood.Web.Auth;

/// <summary>The <c>Admin</c> section: who may become the server's first instance admin.</summary>
internal sealed class AdminOptions
{
    public const string Section = "Admin";

    /// <summary>When set, only the account with this email becomes the first instance admin. Empty lets the first account created have it.</summary>
    public string FirstAdminEmail { get; init; } = "";
}
