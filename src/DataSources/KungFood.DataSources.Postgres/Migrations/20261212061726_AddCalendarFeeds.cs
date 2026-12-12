using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261212061726_AddCalendarFeeds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CalendarFeeds",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                SecretHash = table.Column<byte[]>(type: "bytea", nullable: false),
                TurnedOnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CalendarFeeds", x => x.HouseholdId);
                table.ForeignKey(
                    name: "FK_CalendarFeeds_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CalendarFeeds_SecretHash",
            table: "CalendarFeeds",
            column: "SecretHash",
            unique: true);

        migrationBuilder.Sql(
            """
            CREATE FUNCTION public.kungfood_calendar_secret_hash() RETURNS bytea
                LANGUAGE sql STABLE
                AS $$ SELECT decode(nullif(current_setting('kungfood.calendar_secret_hash', true), ''), 'hex') $$;

            ALTER TABLE "CalendarFeeds" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "CalendarFeeds" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "CalendarFeeds"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            CREATE POLICY find_by_secret_hash ON "CalendarFeeds" FOR SELECT
                USING ("SecretHash" = public.kungfood_calendar_secret_hash());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY find_by_secret_hash ON "CalendarFeeds";
            DROP POLICY household_isolation ON "CalendarFeeds";
            DROP FUNCTION public.kungfood_calendar_secret_hash();
            """);

        migrationBuilder.DropTable(
            name: "CalendarFeeds");
    }
}
