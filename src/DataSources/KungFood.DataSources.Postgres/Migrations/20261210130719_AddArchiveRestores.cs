using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210130719_AddArchiveRestores : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ArchiveRestores",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StartedBy = table.Column<Guid>(type: "uuid", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Size = table.Column<long>(type: "bigint", nullable: false),
                Status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                BlobId = table.Column<Guid>(type: "uuid", nullable: true),
                RecipesTotal = table.Column<int>(type: "integer", nullable: false),
                RecipesDone = table.Column<int>(type: "integer", nullable: false),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Failure = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                Summary = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ArchiveRestores", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_ArchiveRestores_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ArchiveRestores_HouseholdId_StartedAt",
            table: "ArchiveRestores",
            columns: new[] { "HouseholdId", "StartedAt" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "ArchiveRestores" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ArchiveRestores" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "ArchiveRestores"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP POLICY household_isolation ON "ArchiveRestores";""");

        migrationBuilder.DropTable(
            name: "ArchiveRestores");
    }
}
