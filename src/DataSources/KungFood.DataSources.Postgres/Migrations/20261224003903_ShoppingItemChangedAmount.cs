using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261224003903_ShoppingItemChangedAmount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<BigInteger>(
            name: "AmountDenominator",
            table: "ShoppingItems",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "AmountNumerator",
            table: "ShoppingItems",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "AmountToDenominator",
            table: "ShoppingItems",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "AmountToNumerator",
            table: "ShoppingItems",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AmountUnit",
            table: "ShoppingItems",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ShoppingItems_Amount",
            table: "ShoppingItems",
            sql: "(\"AmountNumerator\" IS NULL AND \"AmountDenominator\" IS NULL AND \"AmountToNumerator\" IS NULL AND \"AmountToDenominator\" IS NULL AND \"AmountUnit\" IS NULL) OR (\"AmountNumerator\" IS NOT NULL AND \"AmountDenominator\" IS NOT NULL AND \"AmountNumerator\" > 0 AND \"AmountDenominator\" > 0 AND ((\"AmountToNumerator\" IS NULL AND \"AmountToDenominator\" IS NULL) OR (\"AmountToNumerator\" IS NOT NULL AND \"AmountToDenominator\" IS NOT NULL AND \"AmountToDenominator\" > 0 AND \"AmountToNumerator\" * \"AmountDenominator\" >= \"AmountNumerator\" * \"AmountToDenominator\")))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ShoppingItems_Amount",
            table: "ShoppingItems");

        migrationBuilder.DropColumn(
            name: "AmountDenominator",
            table: "ShoppingItems");

        migrationBuilder.DropColumn(
            name: "AmountNumerator",
            table: "ShoppingItems");

        migrationBuilder.DropColumn(
            name: "AmountToDenominator",
            table: "ShoppingItems");

        migrationBuilder.DropColumn(
            name: "AmountToNumerator",
            table: "ShoppingItems");

        migrationBuilder.DropColumn(
            name: "AmountUnit",
            table: "ShoppingItems");
    }
}
