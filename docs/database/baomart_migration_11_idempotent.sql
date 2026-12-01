BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    DROP INDEX [IX_StockMovements_ReceivingId_LotId] ON [StockMovements];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    DROP INDEX [IX_StockMovements_ReceivingId_ProductId_Legacy] ON [StockMovements];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    ALTER TABLE [StockMovements] DROP CONSTRAINT [FK_StockMovements_Receivings_ReceivingId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    DROP INDEX [IX_StockMovements_ReceivingId] ON [StockMovements];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockMovements]') AND [c].[name] = N'ReceivingId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [StockMovements] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [StockMovements] ALTER COLUMN [ReceivingId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_ReceivingId] ON [StockMovements] ([ReceivingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_Receivings_ReceivingId] FOREIGN KEY ([ReceivingId]) REFERENCES [Receivings] ([ReceivingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [MovementType] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    EXEC(N'UPDATE [StockMovements] SET [MovementType] = N''RECEIPT'' WHERE [MovementType] IS NULL;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockMovements]') AND [c].[name] = N'MovementType');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [StockMovements] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [StockMovements] ALTER COLUMN [MovementType] nvarchar(20) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [SalesOrderId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE TABLE [SalesOrders] (
        [SalesOrderId] uniqueidentifier NOT NULL,
        [OrderCode] nvarchar(40) NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [Subtotal] decimal(18,2) NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_SalesOrders] PRIMARY KEY ([SalesOrderId]),
        CONSTRAINT [CK_SalesOrders_Status] CHECK ([Status] IN ('COMPLETED')),
        CONSTRAINT [CK_SalesOrders_Subtotal_NonNegative] CHECK ([Subtotal] >= 0),
        CONSTRAINT [CK_SalesOrders_TotalAmount_EqualsSubtotal] CHECK ([TotalAmount] = [Subtotal]),
        CONSTRAINT [FK_SalesOrders_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([EmployeeId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE TABLE [Payments] (
        [PaymentId] uniqueidentifier NOT NULL,
        [SalesOrderId] uniqueidentifier NOT NULL,
        [PaymentMethod] nvarchar(20) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [PaidAt] datetime2 NOT NULL,
        [ConfirmedByEmployeeId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([PaymentId]),
        CONSTRAINT [CK_Payments_Amount_Positive] CHECK ([Amount] > 0),
        CONSTRAINT [CK_Payments_PaymentMethod] CHECK ([PaymentMethod] IN ('CASH', 'QR')),
        CONSTRAINT [FK_Payments_Employees_ConfirmedByEmployeeId] FOREIGN KEY ([ConfirmedByEmployeeId]) REFERENCES [Employees] ([EmployeeId]),
        CONSTRAINT [FK_Payments_SalesOrders_SalesOrderId] FOREIGN KEY ([SalesOrderId]) REFERENCES [SalesOrders] ([SalesOrderId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE TABLE [SalesOrderLines] (
        [SalesOrderLineId] uniqueidentifier NOT NULL,
        [SalesOrderId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [SKUSnapshot] nvarchar(50) NOT NULL,
        [ProductNameSnapshot] nvarchar(200) NOT NULL,
        [UnitNameSnapshot] nvarchar(50) NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [LineTotal] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_SalesOrderLines] PRIMARY KEY ([SalesOrderLineId]),
        CONSTRAINT [CK_SalesOrderLines_LineTotal_NonNegative] CHECK ([LineTotal] >= 0),
        CONSTRAINT [CK_SalesOrderLines_Quantity_Positive] CHECK ([Quantity] > 0),
        CONSTRAINT [CK_SalesOrderLines_UnitPrice_NonNegative] CHECK ([UnitPrice] >= 0),
        CONSTRAINT [FK_SalesOrderLines_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([ProductId]),
        CONSTRAINT [FK_SalesOrderLines_SalesOrders_SalesOrderId] FOREIGN KEY ([SalesOrderId]) REFERENCES [SalesOrders] ([SalesOrderId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE TABLE [SalesOrderLineLots] (
        [SalesOrderLineLotId] uniqueidentifier NOT NULL,
        [SalesOrderLineId] uniqueidentifier NOT NULL,
        [LotId] uniqueidentifier NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        CONSTRAINT [PK_SalesOrderLineLots] PRIMARY KEY ([SalesOrderLineLotId]),
        CONSTRAINT [CK_SalesOrderLineLots_Quantity_Positive] CHECK ([Quantity] > 0),
        CONSTRAINT [FK_SalesOrderLineLots_InventoryLots_LotId] FOREIGN KEY ([LotId]) REFERENCES [InventoryLots] ([LotId]),
        CONSTRAINT [FK_SalesOrderLineLots_SalesOrderLines_SalesOrderLineId] FOREIGN KEY ([SalesOrderLineId]) REFERENCES [SalesOrderLines] ([SalesOrderLineId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_ReceivingId_LotId] ON [StockMovements] ([ReceivingId], [LotId]) WHERE [LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_ReceivingId_ProductId_Legacy] ON [StockMovements] ([ReceivingId], [ProductId]) WHERE [LotId] IS NULL AND [ReceivingId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_SalesOrderId] ON [StockMovements] ([SalesOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_SalesOrderId_LotId] ON [StockMovements] ([SalesOrderId], [LotId]) WHERE [SalesOrderId] IS NOT NULL AND [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovements_MovementType_Source] CHECK (([MovementType] = ''RECEIPT'' AND [ReceivingId] IS NOT NULL AND [SalesOrderId] IS NULL) OR ([MovementType] = ''SALE'' AND [ReceivingId] IS NULL AND [SalesOrderId] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_Payments_ConfirmedByEmployeeId] ON [Payments] ([ConfirmedByEmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Payments_SalesOrderId] ON [Payments] ([SalesOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_SalesOrderLineLots_LotId] ON [SalesOrderLineLots] ([LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SalesOrderLineLots_SalesOrderLineId_LotId] ON [SalesOrderLineLots] ([SalesOrderLineId], [LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_SalesOrderLines_ProductId] ON [SalesOrderLines] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SalesOrderLines_SalesOrderId_ProductId] ON [SalesOrderLines] ([SalesOrderId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_SalesOrders_CreatedAt] ON [SalesOrders] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE INDEX [IX_SalesOrders_EmployeeId] ON [SalesOrders] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SalesOrders_OrderCode] ON [SalesOrders] ([OrderCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_SalesOrders_SalesOrderId] FOREIGN KEY ([SalesOrderId]) REFERENCES [SalesOrders] ([SalesOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073833_AddSalesAndSaleStockMovements'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0');
END;

COMMIT;
GO

