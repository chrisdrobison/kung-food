using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261212140000_AddAccessTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AccessTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                SecretHash = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccessTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_AccessTokens_Accounts_AccountId",
                    column: x => x.AccountId,
                    principalTable: "Accounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AccessTokens_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccessTokens_AccountId",
            table: "AccessTokens",
            column: "AccountId");

        migrationBuilder.CreateIndex(
            name: "IX_AccessTokens_HouseholdId_AccountId",
            table: "AccessTokens",
            columns: new[] { "HouseholdId", "AccountId" });

        migrationBuilder.CreateIndex(
            name: "IX_AccessTokens_SecretHash",
            table: "AccessTokens",
            column: "SecretHash",
            unique: true);

        migrationBuilder.Sql(
            """
            CREATE FUNCTION public.kungfood_access_token_hash() RETURNS bytea
                LANGUAGE sql STABLE
                AS $$ SELECT decode(nullif(current_setting('kungfood.access_token_hash', true), ''), 'hex') $$;

            ALTER TABLE "AccessTokens" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "AccessTokens" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "AccessTokens"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            CREATE POLICY find_by_secret_hash ON "AccessTokens" FOR SELECT
                USING ("SecretHash" = public.kungfood_access_token_hash());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY find_by_secret_hash ON "AccessTokens";
            DROP POLICY household_isolation ON "AccessTokens";
            DROP FUNCTION public.kungfood_access_token_hash();
            """);

        migrationBuilder.DropTable(
            name: "AccessTokens");
    }
}
