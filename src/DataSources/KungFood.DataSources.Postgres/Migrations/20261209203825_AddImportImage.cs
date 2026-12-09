using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261209203825_AddImportImage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImageFailure",
            table: "Imports",
            type: "character varying(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImageFormat",
            table: "Imports",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ImageHeight",
            table: "Imports",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ImageOriginalBlobId",
            table: "Imports",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ImagePreviewBlobId",
            table: "Imports",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImageState",
            table: "Imports",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ImageWidth",
            table: "Imports",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ImageFailure",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImageFormat",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImageHeight",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImageOriginalBlobId",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImagePreviewBlobId",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImageState",
            table: "Imports");

        migrationBuilder.DropColumn(
            name: "ImageWidth",
            table: "Imports");
    }
}
