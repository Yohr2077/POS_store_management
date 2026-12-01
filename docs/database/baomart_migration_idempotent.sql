IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050124_InitialAuthentication'
)
BEGIN
    CREATE TABLE [Employees] (
        [EmployeeId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([EmployeeId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050124_InitialAuthentication'
)
BEGIN
    CREATE TABLE [Users] (
        [UserId] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [Email] nvarchar(254) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_Users_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([EmployeeId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050124_InitialAuthentication'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050124_InitialAuthentication'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_EmployeeId] ON [Users] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050124_InitialAuthentication'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130050124_InitialAuthentication', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    IF EXISTS (SELECT 1 FROM [dbo].[Users] WITH (TABLOCKX, HOLDLOCK))
    BEGIN
        ;THROW 51001, N'Cannot apply AddRoleBasedAuthorization because dbo.Users contains existing users.', 1;
    END;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    CREATE TABLE [Roles] (
        [RoleId] uniqueidentifier NOT NULL,
        [RoleCode] nvarchar(50) NOT NULL,
        [RoleName] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsSystemRole] bit NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([RoleId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_RoleCode] ON [Roles] ([RoleCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'RoleId', N'RoleCode', N'RoleName', N'Description', N'IsSystemRole', N'IsActive') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] ON;
    EXEC(N'INSERT INTO [Roles] ([RoleId], [RoleCode], [RoleName], [Description], [IsSystemRole], [IsActive])
    VALUES (''a7438817-5986-4c3b-841e-0c7bc9968e90'', N''ADMIN'', N''Admin'', NULL, CAST(1 AS bit), CAST(1 AS bit)),
    (''4f841337-c251-4daa-aeab-4170e53ee4fd'', N''MANAGER'', N''Manager'', NULL, CAST(1 AS bit), CAST(1 AS bit)),
    (''ec8032b0-13d7-4e28-a092-da9917a750fc'', N''CASHIER'', N''Cashier'', NULL, CAST(1 AS bit), CAST(1 AS bit)),
    (''03e7d5ce-295d-4d4f-aec4-43b6ac13c217'', N''WAREHOUSE_STAFF'', N''Warehouse Staff'', NULL, CAST(1 AS bit), CAST(1 AS bit))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'RoleId', N'RoleCode', N'RoleName', N'Description', N'IsSystemRole', N'IsActive') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    ALTER TABLE [Users] ADD [RoleId] uniqueidentifier NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    CREATE INDEX [IX_Users_RoleId] ON [Users] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    ALTER TABLE [Users] ADD CONSTRAINT [FK_Users_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053147_AddRoleBasedAuthorization'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130071435_AddEmployeeProfileFields'
)
BEGIN
    ALTER TABLE [Employees] ADD [FullName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130071435_AddEmployeeProfileFields'
)
BEGIN
    ALTER TABLE [Employees] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130071435_AddEmployeeProfileFields'
)
BEGIN
    ALTER TABLE [Employees] ADD [PhoneNumber] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130071435_AddEmployeeProfileFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130071435_AddEmployeeProfileFields', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE TABLE [Categories] (
        [CategoryId] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Categories] PRIMARY KEY ([CategoryId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [SupplierId] uniqueidentifier NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ContactName] nvarchar(150) NULL,
        [PhoneNumber] nvarchar(20) NULL,
        [Email] nvarchar(254) NULL,
        [Address] nvarchar(300) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([SupplierId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE TABLE [Products] (
        [ProductId] uniqueidentifier NOT NULL,
        [CategoryId] uniqueidentifier NOT NULL,
        [SKU] nvarchar(50) NOT NULL,
        [Barcode] nvarchar(100) NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(500) NULL,
        [SellingPrice] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Products] PRIMARY KEY ([ProductId]),
        CONSTRAINT [FK_Products_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([CategoryId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categories_Name] ON [Categories] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Products_Barcode] ON [Products] ([Barcode]) WHERE [Barcode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_SKU] ON [Products] ([SKU]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Suppliers_Name] ON [Suppliers] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072816_AddCatalogAndSupplierManagement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130072816_AddCatalogAndSupplierManagement', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [Inventory] (
        [InventoryId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [QuantityOnHand] decimal(18,3) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [Version] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Inventory] PRIMARY KEY ([InventoryId]),
        CONSTRAINT [CK_Inventory_QuantityOnHand_NonNegative] CHECK ([QuantityOnHand] >= 0),
        CONSTRAINT [FK_Inventory_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([ProductId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [PurchaseOrders] (
        [PurchaseId] uniqueidentifier NOT NULL,
        [SupplierId] uniqueidentifier NOT NULL,
        [SupplierNameSnapshot] nvarchar(150) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [Version] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_PurchaseOrders] PRIMARY KEY ([PurchaseId]),
        CONSTRAINT [CK_PurchaseOrders_Status] CHECK ([Status] IN ('DRAFT', 'RECEIVED', 'CANCELLED')),
        CONSTRAINT [FK_PurchaseOrders_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId]),
        CONSTRAINT [FK_PurchaseOrders_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [PurchaseOrderDetails] (
        [PurchaseLineId] uniqueidentifier NOT NULL,
        [PurchaseId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [ProductNameSnapshot] nvarchar(200) NOT NULL,
        [SKUSnapshot] nvarchar(50) NOT NULL,
        [OrderedQuantity] decimal(18,3) NOT NULL,
        [UnitCost] decimal(18,2) NOT NULL,
        [LineTotal] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_PurchaseOrderDetails] PRIMARY KEY ([PurchaseLineId]),
        CONSTRAINT [CK_PurchaseOrderDetails_OrderedQuantity_Positive] CHECK ([OrderedQuantity] > 0),
        CONSTRAINT [CK_PurchaseOrderDetails_UnitCost_NonNegative] CHECK ([UnitCost] >= 0),
        CONSTRAINT [FK_PurchaseOrderDetails_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([ProductId]),
        CONSTRAINT [FK_PurchaseOrderDetails_PurchaseOrders_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [PurchaseOrders] ([PurchaseId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [Receivings] (
        [ReceivingId] uniqueidentifier NOT NULL,
        [PurchaseId] uniqueidentifier NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ConfirmedBy] uniqueidentifier NULL,
        [ConfirmedAt] datetime2 NULL,
        [Version] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Receivings] PRIMARY KEY ([ReceivingId]),
        CONSTRAINT [CK_Receivings_Status] CHECK ([Status] IN ('DRAFT', 'CONFIRMED')),
        CONSTRAINT [FK_Receivings_PurchaseOrders_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [PurchaseOrders] ([PurchaseId]),
        CONSTRAINT [FK_Receivings_Users_ConfirmedBy] FOREIGN KEY ([ConfirmedBy]) REFERENCES [Users] ([UserId]),
        CONSTRAINT [FK_Receivings_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [SupplierPayments] (
        [SupplierPaymentId] uniqueidentifier NOT NULL,
        [PurchaseId] uniqueidentifier NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [PaymentMethod] nvarchar(20) NOT NULL,
        [ReferenceCode] nvarchar(100) NULL,
        [PaidAt] datetime2 NOT NULL,
        [RecordedBy] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_SupplierPayments] PRIMARY KEY ([SupplierPaymentId]),
        CONSTRAINT [CK_SupplierPayments_Amount_Positive] CHECK ([Amount] > 0),
        CONSTRAINT [FK_SupplierPayments_PurchaseOrders_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [PurchaseOrders] ([PurchaseId]),
        CONSTRAINT [FK_SupplierPayments_Users_RecordedBy] FOREIGN KEY ([RecordedBy]) REFERENCES [Users] ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [ReceivingDetails] (
        [ReceivingLineId] uniqueidentifier NOT NULL,
        [ReceivingId] uniqueidentifier NOT NULL,
        [PurchaseLineId] uniqueidentifier NOT NULL,
        [ReceivedQuantity] decimal(18,3) NOT NULL,
        CONSTRAINT [PK_ReceivingDetails] PRIMARY KEY ([ReceivingLineId]),
        CONSTRAINT [CK_ReceivingDetails_ReceivedQuantity_NonNegative] CHECK ([ReceivedQuantity] >= 0),
        CONSTRAINT [FK_ReceivingDetails_PurchaseOrderDetails_PurchaseLineId] FOREIGN KEY ([PurchaseLineId]) REFERENCES [PurchaseOrderDetails] ([PurchaseLineId]),
        CONSTRAINT [FK_ReceivingDetails_Receivings_ReceivingId] FOREIGN KEY ([ReceivingId]) REFERENCES [Receivings] ([ReceivingId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE TABLE [StockMovements] (
        [StockMovementId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [ReceivingId] uniqueidentifier NOT NULL,
        [QuantityChange] decimal(18,3) NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StockMovements] PRIMARY KEY ([StockMovementId]),
        CONSTRAINT [CK_StockMovements_QuantityChange_Positive] CHECK ([QuantityChange] > 0),
        CONSTRAINT [FK_StockMovements_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([ProductId]),
        CONSTRAINT [FK_StockMovements_Receivings_ReceivingId] FOREIGN KEY ([ReceivingId]) REFERENCES [Receivings] ([ReceivingId]),
        CONSTRAINT [FK_StockMovements_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Inventory_ProductId] ON [Inventory] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrderDetails_ProductId] ON [PurchaseOrderDetails] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseOrderDetails_PurchaseId_ProductId] ON [PurchaseOrderDetails] ([PurchaseId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrders_CreatedBy] ON [PurchaseOrders] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrders_Status_CreatedAt] ON [PurchaseOrders] ([Status], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrders_SupplierId] ON [PurchaseOrders] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_ReceivingDetails_PurchaseLineId] ON [ReceivingDetails] ([PurchaseLineId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReceivingDetails_ReceivingId_PurchaseLineId] ON [ReceivingDetails] ([ReceivingId], [PurchaseLineId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_Receivings_ConfirmedBy] ON [Receivings] ([ConfirmedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_Receivings_CreatedBy] ON [Receivings] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Receivings_PurchaseId] ON [Receivings] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_Receivings_Status_CreatedAt] ON [Receivings] ([Status], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_StockMovements_CreatedBy] ON [StockMovements] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_StockMovements_ProductId_CreatedAt] ON [StockMovements] ([ProductId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockMovements_ReceivingId_ProductId] ON [StockMovements] ([ReceivingId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_SupplierPayments_PurchaseId] ON [SupplierPayments] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    CREATE INDEX [IX_SupplierPayments_RecordedBy] ON [SupplierPayments] ([RecordedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130074738_AddPurchasingReceivingInventory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130074738_AddPurchasingReceivingInventory', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    DROP INDEX [IX_StockMovements_ReceivingId_ProductId] ON [StockMovements];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    DROP INDEX [IX_ReceivingDetails_ReceivingId_PurchaseLineId] ON [ReceivingDetails];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    DROP INDEX [IX_Inventory_ProductId] ON [Inventory];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [LotId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [ReceivingDetails] ADD [LotId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [Products] ADD [UnitName] nvarchar(50) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [Inventory] ADD [LotId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [Categories] ADD [RequiresExpiryDate] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE TABLE [InventoryLots] (
        [LotId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [SupplierId] uniqueidentifier NOT NULL,
        [LotCode] nvarchar(100) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
        [ExpiryDate] date NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_InventoryLots] PRIMARY KEY ([LotId]),
        CONSTRAINT [AK_InventoryLots_ProductId_LotId] UNIQUE ([ProductId], [LotId]),
        CONSTRAINT [FK_InventoryLots_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([ProductId]),
        CONSTRAINT [FK_InventoryLots_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([SupplierId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_StockMovements_ProductId_LotId] ON [StockMovements] ([ProductId], [LotId]) WHERE [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_ReceivingId_LotId] ON [StockMovements] ([ReceivingId], [LotId]) WHERE [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_ReceivingId_ProductId_Legacy] ON [StockMovements] ([ReceivingId], [ProductId]) WHERE [LotId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE INDEX [IX_ReceivingDetails_LotId] ON [ReceivingDetails] ([LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy] ON [ReceivingDetails] ([ReceivingId], [PurchaseLineId]) WHERE [LotId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId] ON [ReceivingDetails] ([ReceivingId], [PurchaseLineId], [LotId]) WHERE [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Inventory_LotId] ON [Inventory] ([LotId]) WHERE [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Inventory_ProductId_Legacy] ON [Inventory] ([ProductId]) WHERE [LotId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Inventory_ProductId_LotId] ON [Inventory] ([ProductId], [LotId]) WHERE [LotId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE INDEX [IX_InventoryLots_ExpiryDate] ON [InventoryLots] ([ExpiryDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE INDEX [IX_InventoryLots_ProductId] ON [InventoryLots] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_InventoryLots_ProductId_SupplierId_LotCode] ON [InventoryLots] ([ProductId], [SupplierId], [LotCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    CREATE INDEX [IX_InventoryLots_SupplierId] ON [InventoryLots] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [Inventory] ADD CONSTRAINT [FK_Inventory_InventoryLots_ProductId_LotId] FOREIGN KEY ([ProductId], [LotId]) REFERENCES [InventoryLots] ([ProductId], [LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [ReceivingDetails] ADD CONSTRAINT [FK_ReceivingDetails_InventoryLots_LotId] FOREIGN KEY ([LotId]) REFERENCES [InventoryLots] ([LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_InventoryLots_ProductId_LotId] FOREIGN KEY ([ProductId], [LotId]) REFERENCES [InventoryLots] ([ProductId], [LotId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092904_AddLotBasedInventorySchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130092904_AddLotBasedInventorySchema', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092938_RequireProductUnitName'
)
BEGIN
    IF EXISTS (SELECT 1 FROM [dbo].[Products] WHERE [UnitName] IS NULL OR LEN(LTRIM(RTRIM([UnitName]))) = 0 OR DATALENGTH([UnitName]) <> DATALENGTH(LTRIM(RTRIM([UnitName])))) BEGIN ;THROW 51000, 'Populate Product.UnitName from an approved source before enforcing NOT NULL.', 1; END;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092938_RequireProductUnitName'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'UnitName');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [Products] ALTER COLUMN [UnitName] nvarchar(50) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130092938_RequireProductUnitName'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130092938_RequireProductUnitName', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130100519_RemoveSupplierPayments'
)
BEGIN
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
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130100519_RemoveSupplierPayments'
)
BEGIN
    DROP TABLE [SupplierPayments];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130100519_RemoveSupplierPayments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130100519_RemoveSupplierPayments', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130105547_AddReceivingLifecycle'
)
BEGIN
    DROP INDEX [IX_Receivings_PurchaseId] ON [Receivings];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130105547_AddReceivingLifecycle'
)
BEGIN
    ALTER TABLE [Receivings] DROP CONSTRAINT [CK_Receivings_Status];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130105547_AddReceivingLifecycle'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Receivings_PurchaseId] ON [Receivings] ([PurchaseId]) WHERE [Status] <> ''CANCELLED''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130105547_AddReceivingLifecycle'
)
BEGIN
    EXEC(N'ALTER TABLE [Receivings] ADD CONSTRAINT [CK_Receivings_Status] CHECK ([Status] IN (''DRAFT'', ''CONFIRMED'', ''CANCELLED''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130105547_AddReceivingLifecycle'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130105547_AddReceivingLifecycle', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130115701_AddReceivingLookupIndexes'
)
BEGIN
    CREATE INDEX [IX_StockMovements_ReceivingId] ON [StockMovements] ([ReceivingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130115701_AddReceivingLookupIndexes'
)
BEGIN
    CREATE INDEX [IX_Receivings_PurchaseId_AllStatuses] ON [Receivings] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130115701_AddReceivingLookupIndexes'
)
BEGIN
    CREATE INDEX [IX_ReceivingDetails_ReceivingId] ON [ReceivingDetails] ([ReceivingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130115701_AddReceivingLookupIndexes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130115701_AddReceivingLookupIndexes', N'10.0.0');
END;

COMMIT;
GO

