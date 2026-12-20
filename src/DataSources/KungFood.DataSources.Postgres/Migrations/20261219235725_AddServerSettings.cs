using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219235725_AddServerSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ServerSettings",
            columns: table => new
            {
                Id = table.Column<short>(type: "smallint", nullable: false),
                SignUpMode = table.Column<string>(type: "text", nullable: false, defaultValue: "open")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ServerSettings", x => x.Id);
                table.CheckConstraint("CK_ServerSettings_OneRow", "\"Id\" = 1");
                table.CheckConstraint("CK_ServerSettings_SignUpMode", "\"SignUpMode\" IN ('open', 'invite-only')");
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ServerSettings");
    }
}
