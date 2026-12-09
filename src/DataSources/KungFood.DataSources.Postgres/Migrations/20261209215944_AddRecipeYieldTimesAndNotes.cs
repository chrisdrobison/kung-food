using System.Collections.Generic;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209215944_AddRecipeYieldTimesAndNotes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CookMinutes",
            table: "Recipes",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<List<string>>(
            name: "Notes",
            table: "Recipes",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");

        migrationBuilder.AddColumn<int>(
            name: "PrepMinutes",
            table: "Recipes",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TotalMinutes",
            table: "Recipes",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "YieldDenominator",
            table: "Recipes",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "YieldDenominatorTo",
            table: "Recipes",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "YieldNumerator",
            table: "Recipes",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<BigInteger>(
            name: "YieldNumeratorTo",
            table: "Recipes",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "YieldUnit",
            table: "Recipes",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Recipes_Minutes",
            table: "Recipes",
            sql: "(\"PrepMinutes\" IS NULL OR \"PrepMinutes\" BETWEEN 1 AND 10080) AND (\"CookMinutes\" IS NULL OR \"CookMinutes\" BETWEEN 1 AND 10080) AND (\"TotalMinutes\" IS NULL OR \"TotalMinutes\" BETWEEN 1 AND 10080)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Recipes_Minutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CookMinutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "Notes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "PrepMinutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "TotalMinutes",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "YieldDenominator",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "YieldDenominatorTo",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "YieldNumerator",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "YieldNumeratorTo",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "YieldUnit",
            table: "Recipes");
    }
}
