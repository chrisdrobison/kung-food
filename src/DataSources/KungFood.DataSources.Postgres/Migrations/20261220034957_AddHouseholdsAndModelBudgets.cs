using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220034957_AddHouseholdsAndModelBudgets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "MonthlyModelBudgetUsd",
            table: "ServerSettings",
            type: "numeric(10,2)",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            table: "Households",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "ModelBudgetUsd",
            table: "Households",
            type: "numeric(10,2)",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ServerSettings_MonthlyModelBudgetUsd",
            table: "ServerSettings",
            sql: "\"MonthlyModelBudgetUsd\" BETWEEN 0 AND 10000");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Households_ModelBudgetUsd",
            table: "Households",
            sql: "\"ModelBudgetUsd\" BETWEEN 0 AND 10000");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ServerSettings_MonthlyModelBudgetUsd",
            table: "ServerSettings");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Households_ModelBudgetUsd",
            table: "Households");

        migrationBuilder.DropColumn(
            name: "MonthlyModelBudgetUsd",
            table: "ServerSettings");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Households");

        migrationBuilder.DropColumn(
            name: "ModelBudgetUsd",
            table: "Households");
    }
}
