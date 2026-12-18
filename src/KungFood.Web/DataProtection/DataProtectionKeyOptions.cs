using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace KungFood.Web.DataProtection;

/// <summary>The secret that protects the keys sessions and other protected values are made with.</summary>
internal sealed class DataProtectionKeyOptions
{
    public const string Section = "DataProtection";

    /// <summary>Seals the data protection keys kept in the database. Changing it signs everyone out.</summary>
    [Required]
    [PasswordPropertyText]
    [MinLength(DataProtectionSettings.MinimumSecretLength)]
    public string? KeySecret { get; init; }
}
