using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261217022150_AddRecipeCopiedFrom : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CopiedFromCookbookId",
            table: "Recipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CopiedFromCopiedAt",
            table: "Recipes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CopiedFromHouseholdName",
            table: "Recipes",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CopiedFromRecipeId",
            table: "Recipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "CopiedFromVersion",
            table: "Recipes",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CopiedFromCookbookId",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CopiedFromCopiedAt",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CopiedFromHouseholdName",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CopiedFromRecipeId",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "CopiedFromVersion",
            table: "Recipes");
    }
}
