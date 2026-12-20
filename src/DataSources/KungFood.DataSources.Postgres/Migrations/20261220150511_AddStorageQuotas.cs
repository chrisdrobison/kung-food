using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220150511_AddStorageQuotas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "HouseholdStorageQuotaMb",
            table: "ServerSettings",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "StorageQuotaMb",
            table: "Households",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ServerSettings_HouseholdStorageQuotaMb",
            table: "ServerSettings",
            sql: "\"HouseholdStorageQuotaMb\" BETWEEN 0 AND 1048576");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Households_StorageQuotaMb",
            table: "Households",
            sql: "\"StorageQuotaMb\" BETWEEN 0 AND 1048576");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ServerSettings_HouseholdStorageQuotaMb",
            table: "ServerSettings");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Households_StorageQuotaMb",
            table: "Households");

        migrationBuilder.DropColumn(
            name: "HouseholdStorageQuotaMb",
            table: "ServerSettings");

        migrationBuilder.DropColumn(
            name: "StorageQuotaMb",
            table: "Households");
    }
}
