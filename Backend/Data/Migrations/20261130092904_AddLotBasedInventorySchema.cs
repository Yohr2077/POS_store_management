using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLotBasedInventorySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_ProductId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId",
                table: "ReceivingDetails");

            migrationBuilder.DropIndex(
                name: "IX_Inventory_ProductId",
                table: "Inventory");

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "ReceivingDetails",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UnitName",
                table: "Products",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                table: "Inventory",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresExpiryDate",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "InventoryLots",
                columns: table => new
                {
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "SQL_Latin1_General_CP1_CI_AS"),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryLots", x => x.LotId);
                    table.UniqueConstraint("AK_InventoryLots_ProductId_LotId", x => new { x.ProductId, x.LotId });
                    table.ForeignKey(
                        name: "FK_InventoryLots_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId");
                    table.ForeignKey(
                        name: "FK_InventoryLots_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductId_LotId",
                table: "StockMovements",
                columns: new[] { "ProductId", "LotId" },
                filter: "[LotId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId_LotId",
                table: "StockMovements",
                columns: new[] { "ReceivingId", "LotId" },
                unique: true,
                filter: "[LotId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId_ProductId_Legacy",
                table: "StockMovements",
                columns: new[] { "ReceivingId", "ProductId" },
                unique: true,
                filter: "[LotId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReceivingDetails_LotId",
                table: "ReceivingDetails",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy",
                table: "ReceivingDetails",
                columns: new[] { "ReceivingId", "PurchaseLineId" },
                unique: true,
                filter: "[LotId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId",
                table: "ReceivingDetails",
                columns: new[] { "ReceivingId", "PurchaseLineId", "LotId" },
                unique: true,
                filter: "[LotId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_LotId",
                table: "Inventory",
                column: "LotId",
                unique: true,
                filter: "[LotId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_ProductId_Legacy",
                table: "Inventory",
                column: "ProductId",
                unique: true,
                filter: "[LotId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_ProductId_LotId",
                table: "Inventory",
                columns: new[] { "ProductId", "LotId" },
                filter: "[LotId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_ExpiryDate",
                table: "InventoryLots",
                column: "ExpiryDate");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_ProductId",
                table: "InventoryLots",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_ProductId_SupplierId_LotCode",
                table: "InventoryLots",
                columns: new[] { "ProductId", "SupplierId", "LotCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_SupplierId",
                table: "InventoryLots",
                column: "SupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_Inventory_InventoryLots_ProductId_LotId",
                table: "Inventory",
                columns: new[] { "ProductId", "LotId" },
                principalTable: "InventoryLots",
                principalColumns: new[] { "ProductId", "LotId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ReceivingDetails_InventoryLots_LotId",
                table: "ReceivingDetails",
                column: "LotId",
                principalTable: "InventoryLots",
                principalColumn: "LotId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_InventoryLots_ProductId_LotId",
                table: "StockMovements",
                columns: new[] { "ProductId", "LotId" },
                principalTable: "InventoryLots",
                principalColumns: new[] { "ProductId", "LotId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inventory_InventoryLots_ProductId_LotId",
                table: "Inventory");

            migrationBuilder.DropForeignKey(
                name: "FK_ReceivingDetails_InventoryLots_LotId",
                table: "ReceivingDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_InventoryLots_ProductId_LotId",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "InventoryLots");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ProductId_LotId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_LotId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_ProductId_Legacy",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ReceivingDetails_LotId",
                table: "ReceivingDetails");

            migrationBuilder.DropIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy",
                table: "ReceivingDetails");

            migrationBuilder.DropIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId",
                table: "ReceivingDetails");

            migrationBuilder.DropIndex(
                name: "IX_Inventory_LotId",
                table: "Inventory");

            migrationBuilder.DropIndex(
                name: "IX_Inventory_ProductId_Legacy",
                table: "Inventory");

            migrationBuilder.DropIndex(
                name: "IX_Inventory_ProductId_LotId",
                table: "Inventory");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "ReceivingDetails");

            migrationBuilder.DropColumn(
                name: "UnitName",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LotId",
                table: "Inventory");

            migrationBuilder.DropColumn(
                name: "RequiresExpiryDate",
                table: "Categories");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId_ProductId",
                table: "StockMovements",
                columns: new[] { "ReceivingId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReceivingDetails_ReceivingId_PurchaseLineId",
                table: "ReceivingDetails",
                columns: new[] { "ReceivingId", "PurchaseLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inventory_ProductId",
                table: "Inventory",
                column: "ProductId",
                unique: true);
        }
    }
}
