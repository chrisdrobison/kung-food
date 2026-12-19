using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219033904_FoodScaleMode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ScaleMode",
            table: "Foods",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "Linear");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ScaleMode",
            table: "Foods");
    }
}
