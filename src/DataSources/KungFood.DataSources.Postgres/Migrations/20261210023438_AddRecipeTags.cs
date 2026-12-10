using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210023438_AddRecipeTags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<List<string>>(
            name: "TagKeys",
            table: "Recipes",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");

        migrationBuilder.AddColumn<List<string>>(
            name: "Tags",
            table: "Recipes",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");

        migrationBuilder.CreateIndex(
            name: "IX_Recipes_TagKeys",
            table: "Recipes",
            column: "TagKeys")
            .Annotation("Npgsql:IndexMethod", "gin");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Recipes_Tags",
            table: "Recipes",
            sql: "cardinality(\"Tags\") <= 20 AND cardinality(\"TagKeys\") = cardinality(\"Tags\")");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Recipes_TagKeys",
            table: "Recipes");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Recipes_Tags",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "TagKeys",
            table: "Recipes");

        migrationBuilder.DropColumn(
            name: "Tags",
            table: "Recipes");
    }
}
