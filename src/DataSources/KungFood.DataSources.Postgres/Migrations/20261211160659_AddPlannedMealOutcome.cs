using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261211160659_AddPlannedMealOutcome : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "SkippedAt",
            table: "PlannedMeals",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "PlannedMealId",
            table: "CookLogEntries",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CookLogEntries_HouseholdId_PlannedMealId",
            table: "CookLogEntries",
            columns: new[] { "HouseholdId", "PlannedMealId" },
            unique: true,
            filter: "\"PlannedMealId\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CookLogEntries_HouseholdId_PlannedMealId",
            table: "CookLogEntries");

        migrationBuilder.DropColumn(
            name: "SkippedAt",
            table: "PlannedMeals");

        migrationBuilder.DropColumn(
            name: "PlannedMealId",
            table: "CookLogEntries");
    }
}
