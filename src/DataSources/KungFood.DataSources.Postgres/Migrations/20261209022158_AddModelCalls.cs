using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209022158_AddModelCalls : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ModelCalls",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Capability = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                InputTokens = table.Column<long>(type: "bigint", nullable: false),
                OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                CostUsd = table.Column<decimal>(type: "numeric", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CalledBy = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelCalls", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_ModelCalls_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ModelCalls_HouseholdId_At",
            table: "ModelCalls",
            columns: new[] { "HouseholdId", "At" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "ModelCalls" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ModelCalls" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "ModelCalls"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "ModelCalls";""");

        migrationBuilder.DropTable(
            name: "ModelCalls");
    }
}
