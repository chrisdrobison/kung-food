using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261211201947_AddEaterFoodExclusions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EaterFoodExclusions",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                EaterId = table.Column<Guid>(type: "uuid", nullable: false),
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EaterFoodExclusions", x => new { x.HouseholdId, x.EaterId, x.FoodId });
                table.ForeignKey(
                    name: "FK_EaterFoodExclusions_Eaters_HouseholdId_EaterId",
                    columns: x => new { x.HouseholdId, x.EaterId },
                    principalTable: "Eaters",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql(
            """
            ALTER TABLE "EaterFoodExclusions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "EaterFoodExclusions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "EaterFoodExclusions"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "EaterFoodExclusions";""");

        migrationBuilder.DropTable(
            name: "EaterFoodExclusions");
    }
}
