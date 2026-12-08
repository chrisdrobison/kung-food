using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261208163802_AddRecipeVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecipeVersions",
            columns: table => new
            {
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                SavedBy = table.Column<Guid>(type: "uuid", nullable: false),
                SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Snapshot = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeVersions", x => new { x.RecipeId, x.Version });
                table.ForeignKey(
                    name: "FK_RecipeVersions_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeVersions_HouseholdId_RecipeId",
            table: "RecipeVersions",
            columns: new[] { "HouseholdId", "RecipeId" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "RecipeVersions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeVersions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeVersions"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "RecipeVersions";""");

        migrationBuilder.DropTable(
            name: "RecipeVersions");
    }
}
