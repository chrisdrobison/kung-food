using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220001617_AddPantryBarcodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PantryBarcodes",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Barcode = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PantryBarcodes", x => new { x.HouseholdId, x.Barcode });
                table.ForeignKey(
                    name: "FK_PantryBarcodes_Pantries_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Pantries",
                    principalColumn: "HouseholdId",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PantryBarcodes");
    }
}
