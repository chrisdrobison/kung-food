using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261215164241_AddOAuthServer : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OAuthClients",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ClientId = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                ClientSecret = table.Column<string>(type: "text", nullable: true),
                ClientType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ConsentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                DisplayName = table.Column<string>(type: "text", nullable: true),
                DisplayNames = table.Column<string>(type: "text", nullable: true),
                JsonWebKeySet = table.Column<string>(type: "text", nullable: true),
                Permissions = table.Column<string>(type: "text", nullable: true),
                PostLogoutRedirectUris = table.Column<string>(type: "text", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                RedirectUris = table.Column<string>(type: "text", nullable: true),
                Requirements = table.Column<string>(type: "text", nullable: true),
                Settings = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthClients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OAuthScopes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Description = table.Column<string>(type: "text", nullable: true),
                Descriptions = table.Column<string>(type: "text", nullable: true),
                DisplayName = table.Column<string>(type: "text", nullable: true),
                DisplayNames = table.Column<string>(type: "text", nullable: true),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                Resources = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthScopes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OAuthSigningKeys",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Sealed = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthSigningKeys", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OAuthGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                Scopes = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthGrants", x => x.Id);
                table.ForeignKey(
                    name: "FK_OAuthGrants_OAuthClients_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OAuthClients",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OAuthTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorizationId = table.Column<Guid>(type: "uuid", nullable: true),
                ConcurrencyToken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ExpirationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Payload = table.Column<string>(type: "text", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                RedemptionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ReferenceId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_OAuthTokens_OAuthClients_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OAuthClients",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_OAuthTokens_OAuthGrants_AuthorizationId",
                    column: x => x.AuthorizationId,
                    principalTable: "OAuthGrants",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_OAuthClients_ClientId",
            table: "OAuthClients",
            column: "ClientId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OAuthGrants_ApplicationId_Status_Subject_Type",
            table: "OAuthGrants",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OAuthScopes_Name",
            table: "OAuthScopes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_ApplicationId_Status_Subject_Type",
            table: "OAuthTokens",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_AuthorizationId",
            table: "OAuthTokens",
            column: "AuthorizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_ReferenceId",
            table: "OAuthTokens",
            column: "ReferenceId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OAuthScopes");

        migrationBuilder.DropTable(
            name: "OAuthSigningKeys");

        migrationBuilder.DropTable(
            name: "OAuthTokens");

        migrationBuilder.DropTable(
            name: "OAuthGrants");

        migrationBuilder.DropTable(
            name: "OAuthClients");
    }
}
