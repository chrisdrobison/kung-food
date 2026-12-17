using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261216233722_AddCookbookShares : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CookbookShares",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CookbookId = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                SharedWithHouseholdId = table.Column<Guid>(type: "uuid", nullable: true),
                AcceptedBy = table.Column<Guid>(type: "uuid", nullable: true),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookbookShares", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_CookbookShares_Cookbooks_HouseholdId_CookbookId",
                    columns: x => new { x.HouseholdId, x.CookbookId },
                    principalTable: "Cookbooks",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CookbookShares_Households_SharedWithHouseholdId",
                    column: x => x.SharedWithHouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookShares_CookbookId_SharedWithHouseholdId",
            table: "CookbookShares",
            columns: new[] { "CookbookId", "SharedWithHouseholdId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CookbookShares_HouseholdId_CookbookId",
            table: "CookbookShares",
            columns: new[] { "HouseholdId", "CookbookId" });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookShares_SharedWithHouseholdId",
            table: "CookbookShares",
            column: "SharedWithHouseholdId");

        migrationBuilder.CreateIndex(
            name: "IX_CookbookShares_TokenHash",
            table: "CookbookShares",
            column: "TokenHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CookbookShares");
    }
}
