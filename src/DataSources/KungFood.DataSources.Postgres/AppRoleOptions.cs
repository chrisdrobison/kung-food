using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace KungFood.DataSources.Postgres;

/// <summary>The application's database role, which the migrator creates and the API connects as.</summary>
public sealed class AppRoleOptions
{
    public const string Section = "AppRole";

    /// <summary>The migrator alone reads it and sets it as the <c>kungfood_app</c> role's password. The API's connection string must use it.</summary>
    [Required]
    [PasswordPropertyText]
    public string? Password { get; init; }
}
