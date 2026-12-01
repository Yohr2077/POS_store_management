using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReceivingLookupIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements",
                column: "ReceivingId");

            migrationBuilder.CreateIndex(
                name: "IX_Receivings_PurchaseId_AllStatuses",
                table: "Receivings",
                column: "PurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceivingDetails_ReceivingId",
                table: "ReceivingDetails",
                column: "ReceivingId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ReceivingId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Receivings_PurchaseId_AllStatuses",
                table: "Receivings");

            migrationBuilder.DropIndex(
                name: "IX_ReceivingDetails_ReceivingId",
                table: "ReceivingDetails");
        }
    }
}
