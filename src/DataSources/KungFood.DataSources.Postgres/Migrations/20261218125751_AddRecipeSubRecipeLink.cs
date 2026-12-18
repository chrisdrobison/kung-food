using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261218125751_AddRecipeSubRecipeLink : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SubRecipeId",
            table: "RecipeIngredientLines",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_RecipeIngredientLines_HouseholdId_SubRecipeId",
            table: "RecipeIngredientLines",
            columns: new[] { "HouseholdId", "SubRecipeId" });

        // Only SubRecipeId is set to null: HouseholdId is part of the key and may not be.
        migrationBuilder.Sql(
            """
            ALTER TABLE "RecipeIngredientLines"
            ADD CONSTRAINT "FK_RecipeIngredientLines_Recipes_HouseholdId_SubRecipeId"
            FOREIGN KEY ("HouseholdId", "SubRecipeId") REFERENCES "Recipes" ("HouseholdId", "Id")
            ON DELETE SET NULL ("SubRecipeId");
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_RecipeIngredientLines_Recipes_HouseholdId_SubRecipeId",
            table: "RecipeIngredientLines");

        migrationBuilder.DropIndex(
            name: "IX_RecipeIngredientLines_HouseholdId_SubRecipeId",
            table: "RecipeIngredientLines");

        migrationBuilder.DropColumn(
            name: "SubRecipeId",
            table: "RecipeIngredientLines");
    }
}
