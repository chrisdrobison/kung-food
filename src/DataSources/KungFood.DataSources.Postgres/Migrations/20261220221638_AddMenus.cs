using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261220221638_AddMenus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Menus",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                ServeTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Menus", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_Menus_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MenuDishes",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MenuId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipeTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ScaleNumerator = table.Column<BigInteger>(type: "numeric", nullable: false),
                ScaleDenominator = table.Column<BigInteger>(type: "numeric", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MenuDishes", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_MenuDishes_Position", "\"Position\" >= 0");
                table.CheckConstraint("CK_MenuDishes_Scale", "\"ScaleNumerator\" > 0 AND \"ScaleDenominator\" > 0");
                table.ForeignKey(
                    name: "FK_MenuDishes_Menus_HouseholdId_MenuId",
                    columns: x => new { x.HouseholdId, x.MenuId },
                    principalTable: "Menus",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MenuDishes_HouseholdId_MenuId_Position",
            table: "MenuDishes",
            columns: new[] { "HouseholdId", "MenuId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_Menus_HouseholdId_Date_ServeTime",
            table: "Menus",
            columns: new[] { "HouseholdId", "Date", "ServeTime" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MenuDishes");

        migrationBuilder.DropTable(
            name: "Menus");
    }
}
