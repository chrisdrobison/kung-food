using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261207131124_Accounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Accounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "citext", maxLength: 254, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Accounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AccountPasskeys",
            columns: table => new
            {
                CredentialId = table.Column<byte[]>(type: "bytea", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                PublicKey = table.Column<byte[]>(type: "bytea", nullable: false),
                SignCount = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Transports = table.Column<string[]>(type: "text[]", nullable: false),
                IsUserVerified = table.Column<bool>(type: "boolean", nullable: false),
                IsBackupEligible = table.Column<bool>(type: "boolean", nullable: false),
                IsBackedUp = table.Column<bool>(type: "boolean", nullable: false),
                AttestationObject = table.Column<byte[]>(type: "bytea", nullable: false),
                ClientDataJson = table.Column<byte[]>(type: "bytea", nullable: false),
                Aaguid = table.Column<byte[]>(type: "bytea", nullable: true),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountPasskeys", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_AccountPasskeys_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccountPasskeys_AccountId",
            table: "AccountPasskeys",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "Accounts",
            column: "Email",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccountPasskeys");

        migrationBuilder.DropTable(
            name: "Accounts");
    }
}
