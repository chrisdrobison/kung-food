using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209023012_AddRecipeProvenance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ProvenanceImportId",
            table: "Recipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ProvenanceImportedAt",
            table: "Recipes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProvenanceMethod",
            table: "Recipes",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ProvenanceParserVersion",
            table: "Recipes",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProvenanceSourceUrl",
            table: "Recipes",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RecipeId",
            table: "Imports",
            type: "uuid",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProvenanceImportId",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "ProvenanceImportedAt",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "ProvenanceMethod",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "ProvenanceParserVersion",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "ProvenanceSourceUrl",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "RecipeId",
            table: "Imports");
    }
}
