using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210152802_AddCookLog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CookLogEntries",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                CookedOn = table.Column<DateOnly>(type: "date", nullable: false),
                ScaleNumerator = table.Column<long>(type: "bigint", nullable: false),
                ScaleDenominator = table.Column<long>(type: "bigint", nullable: false),
                Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookLogEntries", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_CookLogEntries_Scale", "\"ScaleNumerator\" BETWEEN 1 AND 1000000 AND \"ScaleDenominator\" BETWEEN 1 AND 1000000");
                table.ForeignKey(
                    name: "FK_CookLogEntries_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CookLogEntries_Recipes_HouseholdId_RecipeId",
                    columns: x => new { x.HouseholdId, x.RecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CookLogVerdicts",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                EaterId = table.Column<Guid>(type: "uuid", nullable: false),
                EaterName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Verdict = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookLogVerdicts", x => new { x.HouseholdId, x.EntryId, x.EaterId });
                table.ForeignKey(
                    name: "FK_CookLogVerdicts_CookLogEntries_HouseholdId_EntryId",
                    columns: x => new { x.HouseholdId, x.EntryId },
                    principalTable: "CookLogEntries",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CookLogEntries_HouseholdId_RecipeId_CookedOn",
            table: "CookLogEntries",
            columns: new[] { "HouseholdId", "RecipeId", "CookedOn" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "CookLogEntries" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "CookLogEntries" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "CookLogEntries"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "CookLogVerdicts" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "CookLogVerdicts" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "CookLogVerdicts"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY household_isolation ON "CookLogVerdicts";
            DROP POLICY household_isolation ON "CookLogEntries";
            """);

        migrationBuilder.DropTable(
            name: "CookLogVerdicts");

        migrationBuilder.DropTable(
            name: "CookLogEntries");
    }
}
