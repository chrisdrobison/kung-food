using System;
using System.Numerics;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261210205440_AddShoppingList : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ShoppingLists",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShoppingLists", x => x.HouseholdId);
                table.ForeignKey(
                    name: "FK_ShoppingLists_Households_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "Households",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ShoppingItems",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FoodId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Checked = table.Column<bool>(type: "boolean", nullable: false),
                AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShoppingItems", x => new { x.HouseholdId, x.Id });
                table.ForeignKey(
                    name: "FK_ShoppingItems_ShoppingLists_HouseholdId",
                    column: x => x.HouseholdId,
                    principalTable: "ShoppingLists",
                    principalColumn: "HouseholdId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ShoppingContributions",
            columns: table => new
            {
                HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                RecipeId = table.Column<Guid>(type: "uuid", nullable: true),
                RecipeTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                LineText = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                QuantityNumerator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityDenominator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityToNumerator = table.Column<BigInteger>(type: "numeric", nullable: true),
                QuantityToDenominator = table.Column<BigInteger>(type: "numeric", nullable: true),
                Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                ScaleNumerator = table.Column<BigInteger>(type: "numeric", nullable: false),
                ScaleDenominator = table.Column<BigInteger>(type: "numeric", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShoppingContributions", x => new { x.HouseholdId, x.Id });
                table.CheckConstraint("CK_ShoppingContributions_Quantity", "(\"QuantityNumerator\" IS NULL AND \"QuantityDenominator\" IS NULL AND \"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL AND \"Unit\" IS NULL) OR (\"QuantityNumerator\" >= 0 AND \"QuantityDenominator\" > 0 AND ((\"QuantityToNumerator\" IS NULL AND \"QuantityToDenominator\" IS NULL) OR (\"QuantityToNumerator\" IS NOT NULL AND \"QuantityToDenominator\" IS NOT NULL AND \"QuantityToDenominator\" > 0 AND \"QuantityToNumerator\" * \"QuantityDenominator\" >= \"QuantityNumerator\" * \"QuantityToDenominator\")))");
                table.ForeignKey(
                    name: "FK_ShoppingContributions_ShoppingItems_HouseholdId_ItemId",
                    columns: x => new { x.HouseholdId, x.ItemId },
                    principalTable: "ShoppingItems",
                    principalColumns: new[] { "HouseholdId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingContributions_HouseholdId_ItemId_Position",
            table: "ShoppingContributions",
            columns: new[] { "HouseholdId", "ItemId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingContributions_HouseholdId_RecipeId",
            table: "ShoppingContributions",
            columns: new[] { "HouseholdId", "RecipeId" });

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingItems_HouseholdId_Position",
            table: "ShoppingItems",
            columns: new[] { "HouseholdId", "Position" });

        migrationBuilder.Sql(
            """
            ALTER TABLE "ShoppingLists" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ShoppingLists" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "ShoppingLists"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "ShoppingItems" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ShoppingItems" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "ShoppingItems"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());

            ALTER TABLE "ShoppingContributions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ShoppingContributions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "ShoppingContributions"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP POLICY household_isolation ON "ShoppingContributions";
            DROP POLICY household_isolation ON "ShoppingItems";
            DROP POLICY household_isolation ON "ShoppingLists";
            """);

        migrationBuilder.DropTable(
            name: "ShoppingContributions");

        migrationBuilder.DropTable(
            name: "ShoppingItems");

        migrationBuilder.DropTable(
            name: "ShoppingLists");
    }
}
