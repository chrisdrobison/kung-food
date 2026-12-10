using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209233142_AddRecipeSearch : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecipeSearch",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                Vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeSearch", x => new { x.HouseholdId, x.RecipeId });
                table.ForeignKey(
                    name: "FK_RecipeSearch_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSearch_Text",
            table: "RecipeSearch",
            column: "Text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSearch_Vector",
            table: "RecipeSearch",
            column: "Vector")
            .Annotation("Npgsql:IndexMethod", "gin");

        // Recipes saved before search get their document here, built as RecipeSearchDocument builds it. The owner is held to row-level
        // security like everyone, so the tables read are released for the backfill and forced again after it.
        migrationBuilder.Sql(
            """
            ALTER TABLE "Recipes" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientGroups" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientLines" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeStepGroups" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSteps" NO FORCE ROW LEVEL SECURITY;

            INSERT INTO "RecipeSearch" ("HouseholdId", "RecipeId", "Title", "Text", "Vector")
            SELECT r."HouseholdId", r."Id",
                   lower(unaccent(r."Title")),
                   lower(unaccent(r."Title" || E'\n' || c.ingredients)),
                   setweight(to_tsvector('english', unaccent(r."Title")), 'A')
                   || setweight(to_tsvector('english', unaccent(c.ingredients)), 'B')
                   || setweight(to_tsvector('english', unaccent(c.body)), 'C')
            FROM "Recipes" r
            CROSS JOIN LATERAL (
                SELECT coalesce((
                           SELECT string_agg(l."Text", E'\n' ORDER BY g."Position", l."Position")
                           FROM "RecipeIngredientGroups" g
                           JOIN "RecipeIngredientLines" l
                             ON l."HouseholdId" = g."HouseholdId" AND l."GroupId" = g."Id"
                           WHERE g."HouseholdId" = r."HouseholdId" AND g."RecipeId" = r."Id"), '') AS ingredients,
                       array_to_string(
                           r."Notes" || array(
                               SELECT s."Text"
                               FROM "RecipeStepGroups" g
                               JOIN "RecipeSteps" s
                                 ON s."HouseholdId" = g."HouseholdId" AND s."GroupId" = g."Id"
                               WHERE g."HouseholdId" = r."HouseholdId" AND g."RecipeId" = r."Id"
                               ORDER BY g."Position", s."Position"),
                           E'\n') AS body
            ) c;

            ALTER TABLE "Recipes" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientGroups" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientLines" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeStepGroups" FORCE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSteps" FORCE ROW LEVEL SECURITY;
            """);

        migrationBuilder.Sql(
            """
            ALTER TABLE "RecipeSearch" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSearch" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeSearch"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "RecipeSearch";""");

        migrationBuilder.DropTable(
            name: "RecipeSearch");
    }
}
