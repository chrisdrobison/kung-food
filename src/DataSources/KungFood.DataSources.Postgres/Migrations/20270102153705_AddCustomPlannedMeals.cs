using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20270102153705_AddCustomPlannedMeals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals");

        migrationBuilder.AddColumn<string>(
            name: "CustomTitle",
            table: "PlannedMeals",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals",
            sql: "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL AND \"LeftoversOf\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'Leftovers' AND \"RecipeId\" IS NULL AND \"CustomTitle\" IS NULL) OR (\"Kind\" = 'Custom' AND \"CustomTitle\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals");

        // The old constraint has no place for either, so these rows go.
        migrationBuilder.Sql(
            """DELETE FROM "PlannedMeals" WHERE "Kind" = 'Custom' OR ("Kind" = 'Leftovers' AND "LeftoversOf" IS NULL)"""
        );

        migrationBuilder.DropColumn(
            name: "CustomTitle",
            table: "PlannedMeals");

        migrationBuilder.AddCheckConstraint(
            name: "CK_PlannedMeals_Kind",
            table: "PlannedMeals",
            sql: "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL AND \"LeftoversOf\" IS NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NULL) OR (\"Kind\" = 'Leftovers' AND \"RecipeId\" IS NULL AND \"LeftoversOf\" IS NOT NULL)");
    }
}
