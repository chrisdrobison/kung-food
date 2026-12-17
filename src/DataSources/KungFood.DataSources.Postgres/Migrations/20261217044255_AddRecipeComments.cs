using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217044255_AddRecipeComments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecipeComments",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CookbookId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                WrittenBy = table.Column<Guid>(type: "uuid", nullable: false),
                WrittenByHouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                WrittenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeComments", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_RecipeComments_Cookbooks_HouseholdId_CookbookId",
                    columns: x => new { x.HouseholdId, x.CookbookId },
                    principalTable: "Cookbooks",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RecipeComments_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeComments_HouseholdId_CookbookId",
            table: "RecipeComments",
            columns: new[] { "HouseholdId", "CookbookId" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeComments_HouseholdId_RecipeId_CookbookId_WrittenAt",
            table: "RecipeComments",
            columns: new[] { "HouseholdId", "RecipeId", "CookbookId", "WrittenAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RecipeComments");
    }
}
