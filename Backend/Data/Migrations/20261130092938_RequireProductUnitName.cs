using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireProductUnitName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "IF EXISTS (SELECT 1 FROM [dbo].[Products] " +
                "WHERE [UnitName] IS NULL " +
                "OR LEN(LTRIM(RTRIM([UnitName]))) = 0 " +
                "OR DATALENGTH([UnitName]) <> DATALENGTH(LTRIM(RTRIM([UnitName])))) " +
                "BEGIN ;THROW 51000, 'Populate Product.UnitName from an approved source before enforcing NOT NULL.', 1; END;");

            migrationBuilder.AlterColumn<string>(
                name: "UnitName",
                table: "Products",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "UnitName",
                table: "Products",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);
        }
    }
}
