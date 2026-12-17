using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217155504_AddCookbookSections : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SectionId",
            table: "CookbookRecipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CookbookSections",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                CookbookId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                NameKey = table.Column<string>(type: "text", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookbookSections", x => new { x.HouseholdId, x.CookbookId, x.Id });
                table.CheckConstraint("CK_CookbookSections_Position", "\"Position\" >= 0");
                table.ForeignKey(
                    name: "FK_CookbookSections_Cookbooks_HouseholdId_CookbookId",
                    columns: x => new { x.HouseholdId, x.CookbookId },
                    principalTable: "Cookbooks",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookRecipes_HouseholdId_CookbookId_SectionId",
            table: "CookbookRecipes",
            columns: new[] { "HouseholdId", "CookbookId", "SectionId" });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookSections_HouseholdId_CookbookId_NameKey",
            table: "CookbookSections",
            columns: new[] { "HouseholdId", "CookbookId", "NameKey" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_CookbookRecipes_CookbookSections_HouseholdId_CookbookId_Sec~",
            table: "CookbookRecipes",
            columns: new[] { "HouseholdId", "CookbookId", "SectionId" },
            principalTable: "CookbookSections",
            principalColumns: new[] { "HouseholdId", "CookbookId", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_CookbookRecipes_CookbookSections_HouseholdId_CookbookId_Sec~",
            table: "CookbookRecipes");

        migrationBuilder.DropTable(
            name: "CookbookSections");

        migrationBuilder.DropIndex(
            name: "IX_CookbookRecipes_HouseholdId_CookbookId_SectionId",
            table: "CookbookRecipes");

        migrationBuilder.DropColumn(
            name: "SectionId",
            table: "CookbookRecipes");
    }
}
