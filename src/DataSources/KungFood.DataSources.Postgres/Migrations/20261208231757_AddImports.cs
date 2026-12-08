using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261208231757_AddImports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Imports",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                StartedBy = table.Column<Guid>(type: "uuid", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Failure = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                SnapshotBlobId = table.Column<Guid>(type: "uuid", nullable: true),
                SnapshotFinalUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                SnapshotFetchedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                SnapshotSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                SnapshotContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                SnapshotSize = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Imports", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_Imports_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql(
            """
            ALTER TABLE "Imports" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Imports" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Imports"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "Imports";""");

        migrationBuilder.DropTable(
            name: "Imports");
    }
}
