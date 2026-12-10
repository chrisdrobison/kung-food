using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210042636_AddCookbooks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Cookbooks",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                NameKey = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Cookbooks", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_Cookbooks_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CookbookRecipes",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                CookbookId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookbookRecipes", x => new { x.HouseholdId, x.CookbookId, x.RecipeId });
                table.CheckConstraint("CK_CookbookRecipes_Position", "\"Position\" >= 0");
                table.ForeignKey(
                    name: "FK_CookbookRecipes_Cookbooks_HouseholdId_CookbookId",
                    columns: x => new { x.HouseholdId, x.CookbookId },
                    principalTable: "Cookbooks",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CookbookRecipes_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookRecipes_HouseholdId_CookbookId_Position",
            table: "CookbookRecipes",
            columns: new[] { "HouseholdId", "CookbookId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookRecipes_HouseholdId_RecipeId",
            table: "CookbookRecipes",
            columns: new[] { "HouseholdId", "RecipeId" });

        migrationBuilder.CreateIndex(
            name: "IX_Cookbooks_HouseholdId_NameKey",
            table: "Cookbooks",
            columns: new[] { "HouseholdId", "NameKey" },
            unique: true);

        migrationBuilder.Sql(
            """
            ALTER TABLE "Cookbooks" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Cookbooks" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Cookbooks"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "CookbookRecipes" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "CookbookRecipes" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "CookbookRecipes"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY household_isolation ON "CookbookRecipes";
            DROP POLICY household_isolation ON "Cookbooks";
            """);

        migrationBuilder.DropTable(
            name: "CookbookRecipes");

        migrationBuilder.DropTable(
            name: "Cookbooks");
    }
}
