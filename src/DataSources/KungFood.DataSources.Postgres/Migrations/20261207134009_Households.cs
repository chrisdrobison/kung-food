using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261207134009_Households : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Households",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Households", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "HouseholdMembers",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_HouseholdMembers", x => new { x.HouseholdId, x.AccountId });
                table.ForeignKey(
                    name: "FK_HouseholdMembers_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_HouseholdMembers_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HouseholdMembers_AccountId",
            table: "HouseholdMembers",
            column: "AccountId");

        // Accounts registered before households existed each get the household they would have started with.
        migrationBuilder.Sql("""
            INSERT INTO "Households" ("Id", "Name")
            SELECT "Id", "DisplayName" || '''s household' FROM "Accounts";

            INSERT INTO "HouseholdMembers" ("HouseholdId", "AccountId", "Role")
            SELECT "Id", "Id", 'Owner' FROM "Accounts";
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "HouseholdMembers");

        migrationBuilder.DropTable(
            name: "Households");
    }
}
