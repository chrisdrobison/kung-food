using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217120116_AddCookbookActivity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SavedByHouseholdId",
            table: "RecipeVersions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "TagsOnly",
            table: "RecipeVersions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AddedAt",
            table: "CookbookRecipes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "AddedBy",
            table: "CookbookRecipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CookbookActivityReads",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                CookbookId = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerHouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                SeenThrough = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CookbookActivityReads", x => new { x.HouseholdId, x.AccountId, x.CookbookId });
                table.ForeignKey(
                    name: "FK_CookbookActivityReads_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CookbookActivityReads_Cookbooks_OwnerHouseholdId_CookbookId",
                    columns: x => new { x.OwnerHouseholdId, x.CookbookId },
                    principalTable: "Cookbooks",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_CookbookActivityReads_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CookbookActivityReads_AccountId",
            table: "CookbookActivityReads",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_CookbookActivityReads_OwnerHouseholdId_CookbookId",
            table: "CookbookActivityReads",
            columns: new[] { "OwnerHouseholdId", "CookbookId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CookbookActivityReads");

        migrationBuilder.DropColumn(
            name: "SavedByHouseholdId",
            table: "RecipeVersions");

        migrationBuilder.DropColumn(
            name: "TagsOnly",
            table: "RecipeVersions");

        migrationBuilder.DropColumn(
            name: "AddedAt",
            table: "CookbookRecipes");

        migrationBuilder.DropColumn(
            name: "AddedBy",
            table: "CookbookRecipes");
    }
}
