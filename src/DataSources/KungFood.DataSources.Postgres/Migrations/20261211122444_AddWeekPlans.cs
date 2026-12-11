using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261211122444_AddWeekPlans : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WeekPlans",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Monday = table.Column<DateOnly>(type: "date", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WeekPlans", x => new { x.HouseholdId, x.Monday });
                table.CheckConstraint("CK_WeekPlans_Monday", "EXTRACT(ISODOW FROM \"Monday\") = 1");
                table.ForeignKey(
                    name: "FK_WeekPlans_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlannedMeals",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Monday = table.Column<DateOnly>(type: "date", nullable: false),
                Day = table.Column<DateOnly>(type: "date", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: true),
                RecipeTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                ScaleNumerator = table.Column<BigInteger>(type: "numeric", nullable: false),
                ScaleDenominator = table.Column<BigInteger>(type: "numeric", nullable: false),
                EaterIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlannedMeals", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_PlannedMeals_Day", "\"Day\" >= \"Monday\" AND \"Day\" <= \"Monday\" + 6");
                table.CheckConstraint("CK_PlannedMeals_Kind", "(\"Kind\" = 'Recipe' AND \"RecipeId\" IS NOT NULL) OR (\"Kind\" = 'EatingOut' AND \"RecipeId\" IS NULL)");
                table.CheckConstraint("CK_PlannedMeals_Position", "\"Position\" >= 0");
                table.CheckConstraint("CK_PlannedMeals_Scale", "\"ScaleNumerator\" > 0 AND \"ScaleDenominator\" > 0");
                table.ForeignKey(
                    name: "FK_PlannedMeals_WeekPlans_HouseholdId_Monday",
                    columns: x => new { x.HouseholdId, x.Monday },
                    principalTable: "WeekPlans",
                    principalColumns: new[] { "HouseholdId", "Monday" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlannedMeals_HouseholdId_Monday_Day_Position",
            table: "PlannedMeals",
            columns: new[] { "HouseholdId", "Monday", "Day", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_PlannedMeals_HouseholdId_RecipeId_Day",
            table: "PlannedMeals",
            columns: new[] { "HouseholdId", "RecipeId", "Day" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "WeekPlans" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "WeekPlans" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "WeekPlans"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "PlannedMeals" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "PlannedMeals" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "PlannedMeals"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY household_isolation ON "PlannedMeals";
            DROP POLICY household_isolation ON "WeekPlans";
            """);

        migrationBuilder.DropTable(
            name: "PlannedMeals");

        migrationBuilder.DropTable(
            name: "WeekPlans");
    }
}
