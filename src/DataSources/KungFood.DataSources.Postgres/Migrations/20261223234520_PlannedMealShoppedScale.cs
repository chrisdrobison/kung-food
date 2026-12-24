using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261223234520_PlannedMealShoppedScale : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<BigInteger>(
            name: "ShoppedScaleDenominator",
            table: "PlannedMeals",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "ShoppedScaleNumerator",
            table: "PlannedMeals",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_PlannedMeals_ShoppedScale",
            table: "PlannedMeals",
            sql: "(\"ShoppedScaleNumerator\" IS NULL AND \"ShoppedScaleDenominator\" IS NULL) OR (\"ShoppedScaleNumerator\" IS NOT NULL AND \"ShoppedScaleDenominator\" IS NOT NULL AND \"ShoppedScaleNumerator\" > 0 AND \"ShoppedScaleDenominator\" > 0)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PlannedMeals_ShoppedScale",
            table: "PlannedMeals");

        migrationBuilder.DropColumn(
            name: "ShoppedScaleDenominator",
            table: "PlannedMeals");

        migrationBuilder.DropColumn(
            name: "ShoppedScaleNumerator",
            table: "PlannedMeals");
    }
}
