using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261222224953_PantryOwnItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "FoodId",
            table: "PantryStocks",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100);

        migrationBuilder.AddColumn<string>(
            name: "OwnName",
            table: "PantryStocks",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_PantryStocks_FoodOrOwnName",
            table: "PantryStocks",
            sql: "(\"FoodId\" IS NULL) <> (\"OwnName\" IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PantryStocks_FoodOrOwnName",
            table: "PantryStocks");

        migrationBuilder.DropColumn(
            name: "OwnName",
            table: "PantryStocks");

        migrationBuilder.AlterColumn<string>(
            name: "FoodId",
            table: "PantryStocks",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);
    }
}
