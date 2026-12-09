using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209175331_AddImportParts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ParentId",
            table: "Imports",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PartIndex",
            table: "Imports",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PartTitle",
            table: "Imports",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Imports_HouseholdId_ParentId_PartIndex",
            table: "Imports",
            columns: new[] { "HouseholdId", "ParentId", "PartIndex" },
            unique: true,
            filter: "\"ParentId\" IS NOT NULL AND \"Status\" NOT IN ('Discarded', 'RecipeDeleted')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Imports_HouseholdId_ParentId_PartIndex",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ParentId",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "PartIndex",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "PartTitle",
            table: "Imports");
    }
}
