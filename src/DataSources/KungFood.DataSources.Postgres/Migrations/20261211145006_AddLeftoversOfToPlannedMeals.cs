using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261211145006_AddLeftoversOfToPlannedMeals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals");

        migrationBuilder.AddColumn<Guid>(
            name: "LeftoversOf",
            table: "PlannedMeals",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals",
            sql: "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL AND \"LeftoversOf\" IS NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL) OR (\"Kind\" = 'Leftovers' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NOT NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals");

        migrationBuilder.DropColumn(
            name: "LeftoversOf",
            table: "PlannedMeals");

        migrationBuilder.AddCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals",
            sql: "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL)");
    }
}
