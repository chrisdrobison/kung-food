using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219180654_AddAdminActions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AdminActions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AdminAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                AdminEmail = table.Column<string>(type: "text", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                TargetKind = table.Column<string>(type: "text", nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetName = table.Column<string>(type: "text", nullable: false),
                Details = table.Column<string>(type: "text", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdminActions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AdminActions_AdminAccountId",
            table: "AdminActions",
            column: "AdminAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_AdminActions_At",
            table: "AdminActions",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_AdminActions_TargetId",
            table: "AdminActions",
            column: "TargetId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AdminActions");
    }
}
