using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261208220627_AddStepIngredientLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StepIngredientLinks",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                StepId = table.Column<Guid>(type: "uuid", nullable: false),
                Start = table.Column<int>(type: "integer", nullable: false),
                Length = table.Column<int>(type: "integer", nullable: false),
                LineId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StepIngredientLinks", x => new { x.HouseholdId, x.StepId, x.Start });
                table.CheckConstraint("CK_StepIngredientLinks_Span", "\"Start\" >= 0 AND \"Length\" >= 1");
                table.ForeignKey(
                    name: "FK_StepIngredientLinks_RecipeIngredientLines_HouseholdId_LineId",
                    columns: x => new { x.HouseholdId, x.LineId },
                    principalTable: "RecipeIngredientLines",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_StepIngredientLinks_RecipeSteps_HouseholdId_StepId",
                    columns: x => new { x.HouseholdId, x.StepId },
                    principalTable: "RecipeSteps",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StepIngredientLinks_HouseholdId_LineId",
            table: "StepIngredientLinks",
            columns: new[] { "HouseholdId", "LineId" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "StepIngredientLinks" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "StepIngredientLinks" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "StepIngredientLinks"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "StepIngredientLinks";""");

        migrationBuilder.DropTable(
            name: "StepIngredientLinks");
    }
}
