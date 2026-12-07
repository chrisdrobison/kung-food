using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261207200244_Invitations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Invitations",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<byte[]>(type: "bytea", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UsedBy = table.Column<Guid>(type: "uuid", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_Invitations_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_TokenHash",
            table: "Invitations",
            column: "TokenHash",
            unique: true);

        migrationBuilder.Sql(
            """
            CREATE FUNCTION public.kungfood_invitation_token_hash() RETURNS bytea
                LANGUAGE sql STABLE
                AS $$ SELECT decode(nullif(current_setting('kungfood.invitation_token_hash', true), ''), 'hex') $$;

            ALTER TABLE "Invitations" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Invitations" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Invitations"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            CREATE POLICY find_by_token_hash ON "Invitations" FOR SELECT
                USING ("TokenHash" = public.kungfood_invitation_token_hash());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY find_by_token_hash ON "Invitations";
            DROP POLICY household_isolation ON "Invitations";
            ALTER TABLE "Invitations" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "Invitations" DISABLE ROW LEVEL SECURITY;
            DROP FUNCTION public.kungfood_invitation_token_hash();
            """);

        migrationBuilder.DropTable(
            name: "Invitations");
    }
}
