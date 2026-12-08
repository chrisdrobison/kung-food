using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261208022658_AddRecipes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Recipes",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Recipes", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_Recipes_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RecipeIngredientGroups",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeIngredientGroups", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_RecipeIngredientGroups_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RecipeStepGroups",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeStepGroups", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_RecipeStepGroups_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RecipeIngredientLines",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                QuantityNumerator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityDenominator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityToNumerator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityToDenominator = table.Column<BigInteger>(type: "numeric", nullable: true),
                Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Food = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeIngredientLines", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_RecipeIngredientLines_Quantity", "(\"QuantityNumerator\" IS NULL AND \"QuantityDenominator\" IS NULL AND \"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL AND \"Unit\" IS NULL) OR (\"QuantityNumerator\" >= 0 AND \"QuantityDenominator\" > 0 AND ((\"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL) OR (\"QuantityToNumerator\" IS NOT NULL AND \"QuantityToDenominator\" IS NOT NULL AND \"QuantityToDenominator\" > 0 AND \"QuantityToNumerator\" * \"QuantityDenominator\" >= \"QuantityNumerator\" * \"QuantityToDenominator\")))");
                table.ForeignKey(
                    name: "FK_RecipeIngredientLines_RecipeIngredientGroups_HouseholdId_Gr~",
                    columns: x => new { x.HouseholdId, x.GroupId },
                    principalTable: "RecipeIngredientGroups",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RecipeSteps",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Text = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecipeSteps", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_RecipeSteps_RecipeStepGroups_HouseholdId_GroupId",
                    columns: x => new { x.HouseholdId, x.GroupId },
                    principalTable: "RecipeStepGroups",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeIngredientGroups_HouseholdId_RecipeId",
            table: "RecipeIngredientGroups",
            columns: new[] { "HouseholdId", "RecipeId" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeIngredientLines_HouseholdId_GroupId",
            table: "RecipeIngredientLines",
            columns: new[] { "HouseholdId", "GroupId" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeStepGroups_HouseholdId_RecipeId",
            table: "RecipeStepGroups",
            columns: new[] { "HouseholdId", "RecipeId" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSteps_HouseholdId_GroupId",
            table: "RecipeSteps",
            columns: new[] { "HouseholdId", "GroupId" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "Recipes" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Recipes" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Recipes"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "RecipeIngredientGroups" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientGroups" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeIngredientGroups"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "RecipeIngredientLines" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeIngredientLines" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeIngredientLines"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "RecipeStepGroups" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeStepGroups" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeStepGroups"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "RecipeSteps" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RecipeSteps" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "RecipeSteps"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY household_isolation ON "Recipes";
            DROP POLICY household_isolation ON "RecipeIngredientGroups";
            DROP POLICY household_isolation ON "RecipeIngredientLines";
            DROP POLICY household_isolation ON "RecipeStepGroups";
            DROP POLICY household_isolation ON "RecipeSteps";
            """);

        migrationBuilder.DropTable(
            name: "RecipeIngredientLines");

        migrationBuilder.DropTable(
            name: "RecipeSteps");

        migrationBuilder.DropTable(
            name: "RecipeIngredientGroups");

        migrationBuilder.DropTable(
            name: "RecipeStepGroups");

        migrationBuilder.DropTable(
            name: "Recipes");
    }
}
