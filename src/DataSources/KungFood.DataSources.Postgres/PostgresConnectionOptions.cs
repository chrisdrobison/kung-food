using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace KungFood.DataSources.Postgres;

/// <summary>The connection to the database. Aspire's Npgsql integration reads the same key.</summary>
public sealed class PostgresConnectionOptions
{
    public const string Section = "ConnectionStrings";

    /// <summary>The Npgsql connection string of the database. The API connects as the application role <c>kungfood_app</c>, the migrator as the database's owner, which creates that role.</summary>
    [ConfigurationKeyName(PostgresServices.DatabaseName)]
    [Required]
    [PasswordPropertyText]
    public string? KungFood { get; init; }
}
