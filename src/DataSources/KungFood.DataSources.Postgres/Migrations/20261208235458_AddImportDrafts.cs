using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261208235458_AddImportDrafts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Draft",
            table: "Imports",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SnapshotCharset",
            table: "Imports",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Draft",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "SnapshotCharset",
            table: "Imports");
    }
}
