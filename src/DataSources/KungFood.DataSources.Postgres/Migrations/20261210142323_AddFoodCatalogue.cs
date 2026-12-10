using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210142323_AddFoodCatalogue : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid[]>(
            name: "FoodLineIds",
            table: "RecipeSearch",
            type: "uuid[]",
            nullable: false,
            defaultValueSql: "'{}'::uuid[]");

        migrationBuilder.AddColumn<string[]>(
            name: "FoodNames",
            table: "RecipeSearch",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");

        migrationBuilder.AddColumn<string>(
            name: "FoodText",
            table: "RecipeSearch",
            type: "text",
            nullable: false,
            defaultValueSql: "''");

        migrationBuilder.AddColumn<NpgsqlTsVector>(
            name: "FoodVector",
            table: "RecipeSearch",
            type: "tsvector",
            nullable: false,
            defaultValueSql: "''::tsvector");

        migrationBuilder.CreateTable(
            name: "Foods",
            columns: table => new
            {
                Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Aisle = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Foods", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FoodSeedStates",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                LoadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FoodSeedStates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FoodNames",
            columns: table => new
            {
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FoodNames", x => new { x.FoodId, x.Position });
                table.ForeignKey(
                    name: "FK_FoodNames_Foods_FoodId",
                    column: x => x.FoodId,
                    principalTable: "Foods",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSearch_FoodText",
            table: "RecipeSearch",
            column: "FoodText")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "IX_RecipeSearch_FoodVector",
            table: "RecipeSearch",
            column: "FoodVector")
            .Annotation("Npgsql:IndexMethod", "gin");

        // Reference data, shared by every household and changed only by the migrator, so the app role may read it and nothing else.
        migrationBuilder.Sql(
            """
            REVOKE INSERT, UPDATE, DELETE ON "Foods", "FoodNames" FROM kungfood_app;
            REVOKE ALL ON "FoodSeedStates" FROM kungfood_app;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FoodNames");

        migrationBuilder.DropTable(
            name: "FoodSeedStates");

        migrationBuilder.DropTable(
            name: "Foods");

        migrationBuilder.DropIndex(
            name: "IX_RecipeSearch_FoodText",
            table: "RecipeSearch");

        migrationBuilder.DropIndex(
            name: "IX_RecipeSearch_FoodVector",
            table: "RecipeSearch");

        migrationBuilder.DropColumn(
            name: "FoodLineIds",
            table: "RecipeSearch");

        migrationBuilder.DropColumn(
            name: "FoodNames",
            table: "RecipeSearch");

        migrationBuilder.DropColumn(
            name: "FoodText",
            table: "RecipeSearch");

        migrationBuilder.DropColumn(
            name: "FoodVector",
            table: "RecipeSearch");
    }
}
