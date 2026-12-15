using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261215140344_AddPantry : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Pantries",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Pantries", x => x.HouseholdId);
                table.ForeignKey(
                    name: "FK_Pantries_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PantryLocations",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PantryLocations", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_PantryLocations_Pantries_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Pantries",
                    principalColumn: "HouseholdId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PantryStocks",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationId = table.Column<Guid>(type: "uuid", nullable: false),
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                State = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                AmountNumerator = table.Column<BigInteger>(type: "numeric", nullable: true),
                AmountDenominator = table.Column<BigInteger>(type: "numeric", nullable: true),
                AmountUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PantryStocks", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_PantryStocks_Amount", "(\"AmountNumerator\" IS NULL AND \"AmountDenominator\" IS NULL AND \"AmountUnit\" IS NULL) OR (\"AmountNumerator\" > 0 AND \"AmountDenominator\" > 0)");
                table.ForeignKey(
                    name: "FK_PantryStocks_PantryLocations_HouseholdId_LocationId",
                    columns: x => new { x.HouseholdId, x.LocationId },
                    principalTable: "PantryLocations",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PantryLocations_HouseholdId_Name",
            table: "PantryLocations",
            columns: new[] { "HouseholdId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PantryLocations_HouseholdId_Position",
            table: "PantryLocations",
            columns: new[] { "HouseholdId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_PantryStocks_HouseholdId_LocationId_FoodId",
            table: "PantryStocks",
            columns: new[] { "HouseholdId", "LocationId", "FoodId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PantryStocks");

        migrationBuilder.DropTable(
            name: "PantryLocations");

        migrationBuilder.DropTable(
            name: "Pantries");
    }
}
