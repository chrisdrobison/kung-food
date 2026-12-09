using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209131658_AddImportSourceKind : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "SourceUrl",
            table: "Imports",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(2048)",
            oldMaxLength: 2048);

        migrationBuilder.AddColumn<string>(
            name: "SourceKind",
            table: "Imports",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "Url");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SourceKind",
            table: "Imports");

        migrationBuilder.AlterColumn<string>(
            name: "SourceUrl",
            table: "Imports",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(2048)",
            oldMaxLength: 2048,
            oldNullable: true);
    }
}
