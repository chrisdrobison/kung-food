using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261219180417_AddStoredBlobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StorageChecks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RanAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ObjectsListed = table.Column<int>(type: "integer", nullable: false),
                RowsAdded = table.Column<int>(type: "integer", nullable: false),
                UnrecordedCount = table.Column<int>(type: "integer", nullable: false),
                UnrecordedBytes = table.Column<long>(type: "bigint", nullable: false),
                MissingCount = table.Column<int>(type: "integer", nullable: false),
                MissingBytes = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StorageChecks", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StoredBlobs",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                BlobId = table.Column<Guid>(type: "uuid", nullable: false),
                Bytes = table.Column<long>(type: "bigint", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                StoredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoredBlobs", x => new { x.HouseholdId, x.BlobId });
                table.ForeignKey(
                    name: "FK_StoredBlobs_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StorageChecks_Kind_RanAt",
            table: "StorageChecks",
            columns: new[] { "Kind", "RanAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StorageChecks");

        migrationBuilder.DropTable(
            name: "StoredBlobs");
    }
}
