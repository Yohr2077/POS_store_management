using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReceivingLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Receivings_PurchaseId",
                table: "Receivings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Receivings_Status",
                table: "Receivings");

            migrationBuilder.CreateIndex(
                name: "IX_Receivings_PurchaseId",
                table: "Receivings",
                column: "PurchaseId",
                unique: true,
                filter: "[Status] <> 'CANCELLED'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Receivings_Status",
                table: "Receivings",
                sql: "[Status] IN ('DRAFT', 'CONFIRMED', 'CANCELLED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Receivings_PurchaseId",
                table: "Receivings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Receivings_Status",
                table: "Receivings");

            migrationBuilder.CreateIndex(
                name: "IX_Receivings_PurchaseId",
                table: "Receivings",
                column: "PurchaseId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Receivings_Status",
                table: "Receivings",
                sql: "[Status] IN ('DRAFT', 'CONFIRMED')");
        }
    }
}
