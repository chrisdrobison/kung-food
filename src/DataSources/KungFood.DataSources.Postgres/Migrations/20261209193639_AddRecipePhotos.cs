using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209193639_AddRecipePhotos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecipePhotos",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OriginalBlobId = table.Column<Guid>(type: "uuid", nullable: false),
                Format = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Width = table.Column<int>(type: "integer", nullable: false),
                Height = table.Column<int>(type: "integer", nullable: false),
                State = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                Failure = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                Placeholder = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Variants = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                AddedBy = table.Column<Guid>(type: "uuid", nullable: false),
                AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipePhotos", x => new { x.HouseholdId, x.RecipeId });
                table.ForeignKey(
                    name: "FK_RecipePhotos_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipePhotos_HouseholdId_Id",
            table: "RecipePhotos",
            columns: new[] { "HouseholdId", "Id" },
            unique: true);

        migrationBuilder.Sql(
            """
            ALTER TABLE "RecipePhotos" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipePhotos" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipePhotos"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "RecipePhotos";""");

        migrationBuilder.DropTable(
            name: "RecipePhotos");
    }
}
