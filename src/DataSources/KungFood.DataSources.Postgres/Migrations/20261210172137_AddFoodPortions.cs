using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210172137_AddFoodPortions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "FdcId",
            table: "Foods",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Unsized",
            table: "Foods",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "FoodPortions",
            columns: table => new
            {
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Measure = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Preparation = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Amount = table.Column<decimal>(type: "numeric", nullable: false),
                Grams = table.Column<decimal>(type: "numeric", nullable: false),
                Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FoodPortions", x => new { x.FoodId, x.Position });
                table.ForeignKey(
                    name: "FK_FoodPortions_Foods_FoodId",
                    column: x => x.FoodId,
                    principalTable: "Foods",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Reference data like the foods themselves: the app role may read it and nothing else.
        migrationBuilder.Sql(
            """
            REVOKE INSERT, UPDATE, DELETE ON "FoodPortions" FROM kungfood_app;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FoodPortions");

        migrationBuilder.DropColumn(
            name: "FdcId",
            table: "Foods");

        migrationBuilder.DropColumn(
            name: "Unsized",
            table: "Foods");
    }
}
