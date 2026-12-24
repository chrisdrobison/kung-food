using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261224150748_CookbookCovers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Colour",
            table: "Cookbooks",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE "Cookbooks" AS c
            SET "Colour" = (ARRAY['Green', 'Rust', 'Saffron', 'Blue', 'Cream', 'Plum'])[(made.n - 1) % 6 + 1]
            FROM (
                SELECT "HouseholdId", "Id",
                       row_number() OVER (PARTITION BY "HouseholdId" ORDER BY "CreatedAt", "Id") AS n
                FROM "Cookbooks"
            ) AS made
            WHERE c."HouseholdId" = made."HouseholdId" AND c."Id" = made."Id";
            """
        );

        migrationBuilder.AlterColumn<string>(
            name: "Colour",
            table: "Cookbooks",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(10)",
            oldMaxLength: 10,
            oldNullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CoverRecipeId",
            table: "Cookbooks",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "DifferentRecipes",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                FirstRecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                SecondRecipeId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DifferentRecipes", x => new { x.HouseholdId, x.FirstRecipeId, x.SecondRecipeId });
                table.CheckConstraint("CK_DifferentRecipes_Order", "\"FirstRecipeId\" < \"SecondRecipeId\"");
                table.ForeignKey(
                    name: "FK_DifferentRecipes_Recipes_HouseholdId_FirstRecipeId",
                    columns: x => new { x.HouseholdId, x.FirstRecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DifferentRecipes_Recipes_HouseholdId_SecondRecipeId",
                    columns: x => new { x.HouseholdId, x.SecondRecipeId },
                    principalTable: "Recipes",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DifferentRecipes_HouseholdId_SecondRecipeId",
            table: "DifferentRecipes",
            columns: new[] { "HouseholdId", "SecondRecipeId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DifferentRecipes");

        migrationBuilder.DropColumn(
            name: "Colour",
            table: "Cookbooks");

        migrationBuilder.DropColumn(
            name: "CoverRecipeId",
            table: "Cookbooks");
    }
}
