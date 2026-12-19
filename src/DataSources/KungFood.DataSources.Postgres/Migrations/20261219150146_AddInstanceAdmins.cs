using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219150146_AddInstanceAdmins : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InstanceAdmins",
            columns: table => new
            {
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                GrantedBy = table.Column<Guid>(type: "uuid", nullable: true),
                GrantedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InstanceAdmins", x => x.AccountId);
                table.ForeignKey(
                    name: "FK_InstanceAdmins_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_InstanceAdmins_Accounts_GrantedBy",
                    column: x => x.GrantedBy,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_InstanceAdmins_GrantedBy",
            table: "InstanceAdmins",
            column: "GrantedBy");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InstanceAdmins");
    }
}
