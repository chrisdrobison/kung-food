using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219052220_AddHouseholdFoodWeights : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "HouseholdFoodWeights",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Measure = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Preparation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                Grams = table.Column<decimal>(type: "numeric(8,1)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HouseholdFoodWeights", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_HouseholdFoodWeights_Grams", "\"Grams\" > 0");
                table.ForeignKey(
                    name: "FK_HouseholdFoodWeights_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HouseholdFoodWeights_HouseholdId_FoodId_Measure_Preparation",
            table: "HouseholdFoodWeights",
            columns: new[] { "HouseholdId", "FoodId", "Measure", "Preparation" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_HouseholdFoodWeights_OneVolume",
            table: "HouseholdFoodWeights",
            columns: new[] { "HouseholdId", "FoodId", "Preparation" },
            unique: true,
            filter: "\"Measure\" IN ('cup', 'tbsp', 'tsp', 'floz')")
            .Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HouseholdFoodWeights");
    }
}
