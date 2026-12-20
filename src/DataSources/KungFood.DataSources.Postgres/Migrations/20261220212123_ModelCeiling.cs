using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220212123_ModelCeiling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "ModelCeilingUsd",
            table: "ServerSettings",
            type: "numeric(10,2)",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ServerSettings_ModelCeilingUsd",
            table: "ServerSettings",
            sql: "\"ModelCeilingUsd\" BETWEEN 0 AND 10000");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ServerSettings_ModelCeilingUsd",
            table: "ServerSettings");

        migrationBuilder.DropColumn(
            name: "ModelCeilingUsd",
            table: "ServerSettings");
    }
}
