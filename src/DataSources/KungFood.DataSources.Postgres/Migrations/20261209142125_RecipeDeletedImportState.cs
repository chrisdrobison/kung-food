using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209142125_RecipeDeletedImportState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "UndoneBy",
            table: "Imports",
            newName: "RecipeDeletedBy");

        migrationBuilder.RenameColumn(
            name: "UndoneAt",
            table: "Imports",
            newName: "RecipeDeletedAt");

        migrationBuilder.Sql(
            """
            ALTER TABLE "Imports" NO FORCE ROW LEVEL SECURITY;
            UPDATE "Imports" SET "Status" = 'RecipeDeleted' WHERE "Status" = 'Undone';
            ALTER TABLE "Imports" FORCE ROW LEVEL SECURITY;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER TABLE "Imports" NO FORCE ROW LEVEL SECURITY;
            UPDATE "Imports" SET "Status" = 'Undone' WHERE "Status" = 'RecipeDeleted';
            ALTER TABLE "Imports" FORCE ROW LEVEL SECURITY;
            """);

        migrationBuilder.RenameColumn(
            name: "RecipeDeletedBy",
            table: "Imports",
            newName: "UndoneBy");

        migrationBuilder.RenameColumn(
            name: "RecipeDeletedAt",
            table: "Imports",
            newName: "UndoneAt");
    }
}
