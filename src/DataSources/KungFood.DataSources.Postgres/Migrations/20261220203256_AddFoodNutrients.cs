using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220203256_AddFoodNutrients : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "Calories",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Carbohydrate",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Fat",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Fiber",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Protein",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "SaturatedFat",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Sodium",
            table: "Foods",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Sugars",
            table: "Foods",
            type: "numeric",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Calories",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Carbohydrate",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Fat",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Fiber",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Protein",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "SaturatedFat",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Sodium",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Sugars",
            table: "Foods");
    }
}
