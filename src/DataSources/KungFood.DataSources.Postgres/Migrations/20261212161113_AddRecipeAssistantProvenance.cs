using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261212161113_AddRecipeAssistantProvenance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ProvenanceAssistantTokenId",
            table: "Recipes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProvenanceAssistantTokenName",
            table: "Recipes",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProvenanceAssistantTokenId",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "ProvenanceAssistantTokenName",
            table: "Recipes");
    }
}
