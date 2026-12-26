using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace KungFood.Web.DataProtection;

/// <summary>The secret that protects the keys sessions and other protected values are made with, and the households' model keys.</summary>
internal sealed class DataProtectionKeyOptions
{
    public const string Section = "DataProtection";

    /// <summary>Seals the data protection keys and the households' model keys kept in the database. Changing it signs everyone out and makes each household save its model key again.</summary>
    [Required]
    [PasswordPropertyText]
    [MinLength(DataProtectionSettings.MinimumSecretLength)]
    public string? KeySecret { get; init; }
}
