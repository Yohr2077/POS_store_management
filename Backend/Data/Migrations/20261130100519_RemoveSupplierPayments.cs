using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSupplierPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.SupplierPayments', N'U') IS NULL
                BEGIN
                    ;THROW 51000, 'Expected dbo.SupplierPayments to exist before removal; verify migration history and schema drift.', 1;
                END;

                DECLARE @SupplierPaymentCount bigint;
                SELECT @SupplierPaymentCount = COUNT_BIG(*)
                FROM dbo.SupplierPayments WITH (TABLOCKX, HOLDLOCK);

                IF @SupplierPaymentCount > 0
                BEGIN
                    DECLARE @SupplierPaymentMessage nvarchar(2048) =
                        CONCAT(
                            'dbo.SupplierPayments contains ',
                            @SupplierPaymentCount,
                            ' row(s). Preserve or reconcile this data before retrying the migration.');
                    ;THROW 51001, @SupplierPaymentMessage, 1;
                END;

                DECLARE @ReferencingObject nvarchar(512);
                SELECT TOP (1) @ReferencingObject =
                    CONCAT(
                        QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)),
                        '.',
                        QUOTENAME(OBJECT_NAME(fk.parent_object_id)),
                        ' (',
                        fk.name,
                        ')')
                FROM sys.foreign_keys AS fk
                WHERE fk.referenced_object_id = OBJECT_ID(N'dbo.SupplierPayments')
                ORDER BY fk.name;

                IF @ReferencingObject IS NOT NULL
                BEGIN
                    DECLARE @ForeignKeyMessage nvarchar(2048) =
                        CONCAT(
                            'dbo.SupplierPayments is referenced by ',
                            @ReferencingObject,
                            '. Resolve the dependency before retrying the migration.');
                    ;THROW 51002, @ForeignKeyMessage, 1;
                END;

                -- Dependencies owned by dbo.SupplierPayments itself are dropped together with
                -- the table and must not block the removal:
                --   * CHECK constraints: referencing_id is the constraint (sys.check_constraints,
                --     parent_object_id = the table).
                --   * DEFAULT constraints: referencing_id is the constraint
                --     (sys.default_constraints, parent_object_id = the table).
                --   * Computed columns: referencing_id is the table itself and
                --     referencing_minor_id is the column (sys.computed_columns).
                -- Everything else still blocks, including views, procedures, functions,
                -- triggers (also DML triggers on this table) and constraints of other tables.
                DECLARE @SupplierPaymentsObjectId int = OBJECT_ID(N'dbo.SupplierPayments', N'U');
                DECLARE @ReferencingModule nvarchar(512);
                SELECT TOP (1) @ReferencingModule =
                    CONCAT(
                        QUOTENAME(OBJECT_SCHEMA_NAME(dependency.referencing_id)),
                        '.',
                        QUOTENAME(OBJECT_NAME(dependency.referencing_id)))
                FROM sys.sql_expression_dependencies AS dependency
                WHERE (
                        dependency.referenced_id = @SupplierPaymentsObjectId
                        OR (
                            dependency.referenced_id IS NULL
                            AND dependency.referenced_schema_name = N'dbo'
                            AND dependency.referenced_entity_name = N'SupplierPayments'
                            AND (
                                dependency.referenced_database_name IS NULL
                                OR dependency.referenced_database_name = DB_NAME()
                            )
                        )
                    )
                    AND NOT (
                        dependency.referencing_class = 1
                        AND EXISTS (
                            SELECT 1
                            FROM sys.check_constraints AS owned_check
                            WHERE owned_check.object_id = dependency.referencing_id
                                AND owned_check.parent_object_id = @SupplierPaymentsObjectId
                        )
                    )
                    AND NOT (
                        dependency.referencing_class = 1
                        AND EXISTS (
                            SELECT 1
                            FROM sys.default_constraints AS owned_default
                            WHERE owned_default.object_id = dependency.referencing_id
                                AND owned_default.parent_object_id = @SupplierPaymentsObjectId
                        )
                    )
                    AND NOT (
                        dependency.referencing_class = 1
                        AND dependency.referencing_id = @SupplierPaymentsObjectId
                        AND dependency.referencing_minor_id > 0
                        AND EXISTS (
                            SELECT 1
                            FROM sys.computed_columns AS owned_column
                            WHERE owned_column.object_id = @SupplierPaymentsObjectId
                                AND owned_column.column_id = dependency.referencing_minor_id
                        )
                    )
                ORDER BY dependency.referencing_id;

                IF @ReferencingModule IS NOT NULL
                BEGIN
                    DECLARE @ModuleMessage nvarchar(2048) =
                        CONCAT(
                            'dbo.SupplierPayments is referenced by ',
                            @ReferencingModule,
                            '. Resolve the dependency before retrying the migration.');
                    ;THROW 51003, @ModuleMessage, 1;
                END;
                """);

            migrationBuilder.DropTable(
                name: "SupplierPayments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierPayments",
                columns: table => new
                {
                    SupplierPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPayments", x => x.SupplierPaymentId);
                    table.CheckConstraint("CK_SupplierPayments_Amount_Positive", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_PurchaseOrders_PurchaseId",
                        column: x => x.PurchaseId,
                        principalTable: "PurchaseOrders",
                        principalColumn: "PurchaseId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_Users_RecordedBy",
                        column: x => x.RecordedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PurchaseId",
                table: "SupplierPayments",
                column: "PurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_RecordedBy",
                table: "SupplierPayments",
                column: "RecordedBy");
        }
    }
}
