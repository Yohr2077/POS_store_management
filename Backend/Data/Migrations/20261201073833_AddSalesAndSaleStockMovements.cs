using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesAndSaleStockMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_LotId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_ProductId_Legacy",
                table: "StockMovements");

            // SQL Server rejects ALTER COLUMN while an index or foreign key depends on the
            // column, so the lookup index and the Receivings FK are dropped and recreated
            // unchanged around the nullability change.
            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_Receivings_ReceivingId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReceivingId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements",
                column: "ReceivingId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Receivings_ReceivingId",
                table: "StockMovements",
                column: "ReceivingId",
                principalTable: "Receivings",
                principalColumn: "ReceivingId");

            // MovementType in three steps so existing rows are preserved: add as NULL,
            // classify every existing movement as RECEIPT (all movements before this
            // migration come from Receiving confirmation), then require it.
            migrationBuilder.AddColumn<string>(
                name: "MovementType",
                table: "StockMovements",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            // EXEC defers compilation: in a generated SQL script this UPDATE shares a batch
            // with the ADD COLUMN above, and SQL Server would otherwise reject the new
            // column name when compiling the batch.
            migrationBuilder.Sql(
                "EXEC(N'UPDATE [StockMovements] SET [MovementType] = N''RECEIPT'' WHERE [MovementType] IS NULL;');");

            migrationBuilder.AlterColumn<string>(
                name: "MovementType",
                table: "StockMovements",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesOrderId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SalesOrders",
                columns: table => new
                {
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrders", x => x.SalesOrderId);
                    table.CheckConstraint("CK_SalesOrders_Status", "[Status] IN ('COMPLETED')");
                    table.CheckConstraint("CK_SalesOrders_Subtotal_NonNegative", "[Subtotal] >= 0");
                    table.CheckConstraint("CK_SalesOrders_TotalAmount_EqualsSubtotal", "[TotalAmount] = [Subtotal]");
                    table.ForeignKey(
                        name: "FK_SalesOrders_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeId");
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedByEmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.PaymentId);
                    table.CheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0");
                    table.CheckConstraint("CK_Payments_PaymentMethod", "[PaymentMethod] IN ('CASH', 'QR')");
                    table.ForeignKey(
                        name: "FK_Payments_Employees_ConfirmedByEmployeeId",
                        column: x => x.ConfirmedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeId");
                    table.ForeignKey(
                        name: "FK_Payments_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "SalesOrderId");
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLines",
                columns: table => new
                {
                    SalesOrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SKUSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLines", x => x.SalesOrderLineId);
                    table.CheckConstraint("CK_SalesOrderLines_LineTotal_NonNegative", "[LineTotal] >= 0");
                    table.CheckConstraint("CK_SalesOrderLines_Quantity_Positive", "[Quantity] > 0");
                    table.CheckConstraint("CK_SalesOrderLines_UnitPrice_NonNegative", "[UnitPrice] >= 0");
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId");
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "SalesOrders",
                        principalColumn: "SalesOrderId");
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLineLots",
                columns: table => new
                {
                    SalesOrderLineLotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesOrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLineLots", x => x.SalesOrderLineLotId);
                    table.CheckConstraint("CK_SalesOrderLineLots_Quantity_Positive", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_SalesOrderLineLots_InventoryLots_LotId",
                        column: x => x.LotId,
                        principalTable: "InventoryLots",
                        principalColumn: "LotId");
                    table.ForeignKey(
                        name: "FK_SalesOrderLineLots_SalesOrderLines_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalTable: "SalesOrderLines",
                        principalColumn: "SalesOrderLineId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId_LotId",
                table: "StockMovements",
                columns: new[] { "ReceivingId", "LotId" },
                unique: true,
                filter: "[LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId_ProductId_Legacy",
                table: "StockMovements",
                columns: new[] { "ReceivingId", "ProductId" },
                unique: true,
                filter: "[LotId] IS NULL AND [ReceivingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SalesOrderId",
                table: "StockMovements",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SalesOrderId_LotId",
                table: "StockMovements",
                columns: new[] { "SalesOrderId", "LotId" },
                unique: true,
                filter: "[SalesOrderId] IS NOT NULL AND [LotId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_MovementType_Source",
                table: "StockMovements",
                sql: "([MovementType] = 'RECEIPT' AND [ReceivingId] IS NOT NULL AND [SalesOrderId] IS NULL) OR ([MovementType] = 'SALE' AND [ReceivingId] IS NULL AND [SalesOrderId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ConfirmedByEmployeeId",
                table: "Payments",
                column: "ConfirmedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SalesOrderId",
                table: "Payments",
                column: "SalesOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLineLots_LotId",
                table: "SalesOrderLineLots",
                column: "LotId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLineLots_SalesOrderLineId_LotId",
                table: "SalesOrderLineLots",
                columns: new[] { "SalesOrderLineId", "LotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_ProductId",
                table: "SalesOrderLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_SalesOrderId_ProductId",
                table: "SalesOrderLines",
                columns: new[] { "SalesOrderId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedAt",
                table: "SalesOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_EmployeeId",
                table: "SalesOrders",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_OrderCode",
                table: "SalesOrders",
                column: "OrderCode",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_SalesOrders_SalesOrderId",
                table: "StockMovements",
                column: "SalesOrderId",
                principalTable: "SalesOrders",
                principalColumn: "SalesOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data protection: rolling back would delete sales and make SALE movements
            // (ReceivingId NULL) unrepresentable. Refuse instead of silently removing
            // transaction history; archive or reconcile sales data first.
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM [dbo].[SalesOrders] WITH (TABLOCKX, HOLDLOCK))
                    OR EXISTS (SELECT 1 FROM [dbo].[StockMovements] WITH (TABLOCKX, HOLDLOCK)
                               WHERE [MovementType] <> N'RECEIPT' OR [ReceivingId] IS NULL)
                BEGIN
                    ;THROW 51100, 'Cannot roll back AddSalesAndSaleStockMovements: sales orders or SALE stock movements exist. Preserve or reconcile sales data before rolling back.', 1;
                END;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_SalesOrders_SalesOrderId",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "SalesOrderLineLots");

            migrationBuilder.DropTable(
                name: "SalesOrderLines");

            migrationBuilder.DropTable(
                name: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_LotId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId_ProductId_Legacy",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SalesOrderId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SalesOrderId_LotId",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_MovementType_Source",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "MovementType",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "SalesOrderId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_Receivings_ReceivingId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReceivingId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements",
                column: "ReceivingId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Receivings_ReceivingId",
                table: "StockMovements",
                column: "ReceivingId",
                principalTable: "Receivings",
                principalColumn: "ReceivingId");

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
        }
    }
}
