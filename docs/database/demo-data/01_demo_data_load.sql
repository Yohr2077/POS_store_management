/*
    BaoMart - DEMO DATA LOAD (Task 8.6.2)                                    *** DO NOT RUN WITHOUT APPROVAL ***

    Purpose
      Loads a deterministic demo data set (catalog, suppliers, purchasing, receiving, lots, inventory,
      30 days of POS sales with CASH/QR payments) into an EMPTY business schema.

    What it writes (only these 14 tables, only rows whose GUID starts with DE300000-):
      Categories, Suppliers, Products, PurchaseOrders, PurchaseOrderDetails, Receivings, InventoryLots,
      ReceivingDetails, Inventory, StockMovements, SalesOrders, SalesOrderLines, SalesOrderLineLots, Payments
    Never writes: Users, Employees, Roles, __EFMigrationsHistory, schema objects, logins, permissions.
    Temporary #tables are used for the computation (tempdb only).

    *** TEST-ONLY VERSION (Task 8.6.3) ***
      This version runs ONLY in database BaoMart_DemoData_Test (exact name, checked before the transaction).
      There is no version for the real BaoMart database yet. Do not edit the database guard to run it on
      BaoMart: a separate production version is created only after the test results are approved.

    Safety
      - Runs only in database BaoMart_DemoData_Test, only as login BaoMartApp, only at
        migration 20261201073833_AddSalesAndSaleStockMovements (11 migrations).
      - SET XACT_ABORT ON, one transaction, TRY/CATCH with ROLLBACK; THROW on any failed check.
      - All 14 business tables must be empty (locked with TABLOCKX for the whole transaction), so a second
        run stops before writing anything and can never create duplicates.
      - Exactly one active MANAGER account with an active Employee and active system role must exist; every
        business action is recorded as that MANAGER (User for purchasing/receiving/stock movements,
        Employee for sales and payments).
      - Users/Employees/Roles/__EFMigrationsHistory are only read. Every column of every row is copied into a
        #snapshot at the start (Users.PasswordHash only as its SHA2_256 hash, never copied) and compared
        with the current rows before COMMIT using EXCEPT in both directions, with binary collation and
        DATALENGTH so case-only and trailing-space changes are detected. The tables are also read with
        HOLDLOCK, so other sessions cannot change them while the transaction runs. A SHA2_256 fingerprint
        of each table is printed for comparison with 02_demo_data_verify.sql (informational).
      - Before COMMIT, business checks V01..V24 run on the inserted data; any violation rolls back.

    Business rules mirrored from the Backend (read from source, Task 8.6.1/8.6.2)
      - Line totals: ROUND(quantity * price, 2) half away from zero (SalesService/PurchasingService).
      - SalesOrders.Status = 'COMPLETED', TotalAmount = Subtotal, one Payment per order for the full amount,
        PaidAt = CreatedAt, ConfirmedByEmployeeId = seller (SalesService.CheckoutAsync).
      - OrderCode = 'BM-' + 32 lowercase hex digits (SalesService.CreateOrderCode).
      - FEFO (FefoAllocator): sellable lot = stock > 0 and (ExpiryDate >= store date, or no ExpiryDate and the
        Category does not require one); order ExpiryDate ASC (none last), lot CreatedAt ASC, LotId.
      - Store date = Asia/Ho_Chi_Minh (UTC+7, no DST). All datetime2 columns are stored in UTC.
      - Receiving: lots are created with the draft (CreatedAt = draft time); confirm adds one Inventory row per
        lot and one RECEIPT movement per (Receiving, Lot); PurchaseOrder becomes RECEIVED. Partial receipt is
        allowed (received <= ordered). ExpiryDate must be >= store date at confirm; required when the
        Category requires it. A DRAFT receiving has lots but no Inventory and no movements.
      - Sale: one SALE movement per (SalesOrder, Lot); Inventory.QuantityOnHand is decreased.

    How to run: see docs/database/demo-data/README.md (sqlcmd -I -b -f 65001, login BaoMartApp,
    database BaoMart_DemoData_Test only).
*/
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

/* ------------------------------------------------------------------------------------------------
   0. Guards that need no transaction (fail fast, nothing written)
   ------------------------------------------------------------------------------------------------ */
-- TEST-ONLY: exact database name, binary comparison (no BaoMart, no similar names).
IF DB_NAME() IS NULL OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'BaoMart_DemoData_Test' COLLATE Latin1_General_100_BIN2
BEGIN
    THROW 52001, N'STOP: this test-only script runs only in database BaoMart_DemoData_Test. Nothing was written.', 1;
END;

IF ORIGINAL_LOGIN() <> N'BaoMartApp'
BEGIN
    THROW 52002, N'STOP: run this script as login BaoMartApp (not sa, not BaoMartMigrationRunner). Nothing was written.', 1;
END;

IF (SELECT COUNT(*) FROM dbo.[__EFMigrationsHistory]) <> 11
   OR NOT EXISTS (SELECT 1 FROM dbo.[__EFMigrationsHistory]
                  WHERE MigrationId = N'20261201073833_AddSalesAndSaleStockMovements')
   OR EXISTS (SELECT 1 FROM dbo.[__EFMigrationsHistory]
              WHERE MigrationId > N'20261201073833_AddSalesAndSaleStockMovements')
BEGIN
    THROW 52003, N'STOP: unexpected migration state (expected 11 migrations, latest 20261201073833_AddSalesAndSaleStockMovements). Nothing was written.', 1;
END;

-- Every FK and CHECK constraint on the business tables must be enabled and trusted.
IF EXISTS (
    SELECT 1 FROM sys.foreign_keys f
    WHERE OBJECT_NAME(f.parent_object_id) IN (N'Categories', N'Suppliers', N'Products', N'PurchaseOrders',
          N'PurchaseOrderDetails', N'Receivings', N'InventoryLots', N'ReceivingDetails', N'Inventory',
          N'StockMovements', N'SalesOrders', N'SalesOrderLines', N'SalesOrderLineLots', N'Payments')
      AND (f.is_disabled = 1 OR f.is_not_trusted = 1)
    UNION ALL
    SELECT 1 FROM sys.check_constraints k
    WHERE OBJECT_NAME(k.parent_object_id) IN (N'Categories', N'Suppliers', N'Products', N'PurchaseOrders',
          N'PurchaseOrderDetails', N'Receivings', N'InventoryLots', N'ReceivingDetails', N'Inventory',
          N'StockMovements', N'SalesOrders', N'SalesOrderLines', N'SalesOrderLineLots', N'Payments')
      AND (k.is_disabled = 1 OR k.is_not_trusted = 1))
BEGIN
    THROW 52004, N'STOP: a foreign key or CHECK constraint on a business table is disabled or not trusted. Nothing was written.', 1;
END;

/* ------------------------------------------------------------------------------------------------
   1. Temporary working tables (tempdb). Demo GUID layout:
        DE300000-TTTT-4000-8000-NNNNNNNNNNNN   TTTT = entity type, N = sequence number (decimal digits)
      0001 Category  0002 Supplier  0003 Product  0004 PurchaseOrder  0005 PurchaseOrderDetail
      0006 Receiving 0007 ReceivingDetail 0008 InventoryLot 0009 Inventory 000A StockMovement
      000B SalesOrder 000C SalesOrderLine 000D SalesOrderLineLot 000E Payment
      00F4 PurchaseOrder.Version  00F6 Receiving.Version  00F9 Inventory.Version
   ------------------------------------------------------------------------------------------------ */
DROP TABLE IF EXISTS #Cat, #Sup, #Prod, #PO, #POLine, #Rec, #Lot, #LotStock, #SO, #SOLine, #Alloc, #Picked,
                     #Check, #SnapUsers, #SnapEmployees, #SnapRoles, #SnapMigrations;

CREATE TABLE #Cat (
    n int NOT NULL PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Description nvarchar(500) NULL,
    RequiresExpiryDate bit NOT NULL,
    CategoryId AS CONVERT(uniqueidentifier, 'DE300000-0001-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #Sup (
    n int NOT NULL PRIMARY KEY,
    Name nvarchar(150) NOT NULL,
    ContactName nvarchar(150) NULL,
    PhoneNumber nvarchar(20) NULL,
    Email nvarchar(254) NULL,
    Address nvarchar(300) NULL,
    IsActive bit NOT NULL,
    SupplierId AS CONVERT(uniqueidentifier, 'DE300000-0002-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

-- QtyKind: 1 = 1..3 units, 2 = 1..6 units, 3 = sold by weight (1 / 2 / 2.5 / 5 kg), 4 = exactly 1 unit
CREATE TABLE #Prod (
    n int NOT NULL PRIMARY KEY,
    CatN int NOT NULL,
    SKU nvarchar(50) NOT NULL,
    Barcode nvarchar(100) NULL,
    Name nvarchar(200) NOT NULL,
    Description nvarchar(500) NULL,
    UnitName nvarchar(50) NOT NULL,
    SellingPrice decimal(18,2) NOT NULL,
    UnitCost decimal(18,2) NOT NULL,
    IsActive bit NOT NULL,
    QtyKind tinyint NOT NULL,
    ProductId AS CONVERT(uniqueidentifier, 'DE300000-0003-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #PO (
    n int NOT NULL PRIMARY KEY,
    SupN int NOT NULL,
    Status nvarchar(20) NOT NULL,
    CreatedLocal datetime2(7) NOT NULL,
    PurchaseId AS CONVERT(uniqueidentifier, 'DE300000-0004-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    VersionId AS CONVERT(uniqueidentifier, 'DE300000-00F4-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #POLine (
    n int NOT NULL PRIMARY KEY,
    PoN int NOT NULL,
    ProdN int NOT NULL,
    OrderedQuantity decimal(18,3) NOT NULL,
    PurchaseLineId AS CONVERT(uniqueidentifier, 'DE300000-0005-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #Rec (
    n int NOT NULL PRIMARY KEY,
    PoN int NOT NULL,
    Status nvarchar(20) NOT NULL,
    CreatedLocal datetime2(7) NOT NULL,
    ConfirmedLocal datetime2(7) NULL,
    ReceivingId AS CONVERT(uniqueidentifier, 'DE300000-0006-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    VersionId AS CONVERT(uniqueidentifier, 'DE300000-00F6-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

-- One lot per receiving line (a purchase line may be split into several lots).
CREATE TABLE #Lot (
    n int NOT NULL PRIMARY KEY,
    RecN int NOT NULL,
    PoLineN int NOT NULL,
    LotCode nvarchar(100) NOT NULL,
    ExpiryDate date NULL,
    ReceivedQuantity decimal(18,3) NOT NULL,
    LotId AS CONVERT(uniqueidentifier, 'DE300000-0008-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    ReceivingLineId AS CONVERT(uniqueidentifier, 'DE300000-0007-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    InventoryId AS CONVERT(uniqueidentifier, 'DE300000-0009-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    InventoryVersion AS CONVERT(uniqueidentifier, 'DE300000-00F9-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    ReceiptMovementId AS CONVERT(uniqueidentifier, 'DE300000-000A-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #LotStock (
    LotId uniqueidentifier NOT NULL PRIMARY KEY,
    LotN int NOT NULL,
    ProdN int NOT NULL,
    ExpiryDate date NULL,
    LotCreatedUtc datetime2(7) NOT NULL,
    AvailableFromUtc datetime2(7) NOT NULL,
    RequiresExpiry bit NOT NULL,
    Remaining decimal(18,3) NOT NULL);

CREATE TABLE #SO (
    n int NOT NULL PRIMARY KEY,
    CreatedUtc datetime2(7) NOT NULL,
    PaymentMethod nvarchar(20) NOT NULL,
    Subtotal decimal(18,2) NOT NULL,
    SalesOrderId AS CONVERT(uniqueidentifier, 'DE300000-000B-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    PaymentId AS CONVERT(uniqueidentifier, 'DE300000-000E-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #SOLine (
    n int NOT NULL PRIMARY KEY,
    SoN int NOT NULL,
    ProdN int NOT NULL,
    Quantity decimal(18,3) NOT NULL,
    UnitPrice decimal(18,2) NOT NULL,
    LineTotal decimal(18,2) NOT NULL,
    SalesOrderLineId AS CONVERT(uniqueidentifier, 'DE300000-000C-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)));

CREATE TABLE #Alloc (
    n int NOT NULL PRIMARY KEY,
    LineN int NOT NULL,
    LotId uniqueidentifier NOT NULL,
    Quantity decimal(18,3) NOT NULL,
    CreatedUtc datetime2(7) NOT NULL,
    SalesOrderLineLotId AS CONVERT(uniqueidentifier, 'DE300000-000D-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), n), 12)),
    SaleMovementId AS CONVERT(uniqueidentifier, 'DE300000-000A-4000-8000-' + RIGHT('000000000000' + CONVERT(varchar(12), 100000 + n), 12)));

CREATE TABLE #Picked (ProdN int NOT NULL PRIMARY KEY);
CREATE TABLE #Check (Code char(3) NOT NULL PRIMARY KEY, Description nvarchar(200) NOT NULL, Violations int NOT NULL);

-- Full snapshots of the protected tables (every column; text with binary collation + DATALENGTH so
-- case-only and trailing-space changes compare as different). Users.PasswordHash is kept only as SHA2_256.
CREATE TABLE #SnapUsers (
    UserId uniqueidentifier NOT NULL PRIMARY KEY,
    EmployeeId uniqueidentifier NOT NULL,
    Email nvarchar(254) COLLATE Latin1_General_100_BIN2 NOT NULL,
    EmailBytes int NOT NULL,
    PasswordHashSha256 varbinary(32) NOT NULL,
    IsActive bit NOT NULL,
    RoleId uniqueidentifier NOT NULL);
CREATE TABLE #SnapEmployees (
    EmployeeId uniqueidentifier NOT NULL PRIMARY KEY,
    FullName nvarchar(150) COLLATE Latin1_General_100_BIN2 NULL,
    FullNameBytes int NULL,
    IsActive bit NOT NULL,
    PhoneNumber nvarchar(20) COLLATE Latin1_General_100_BIN2 NULL,
    PhoneNumberBytes int NULL);
CREATE TABLE #SnapRoles (
    RoleId uniqueidentifier NOT NULL PRIMARY KEY,
    RoleCode nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    RoleCodeBytes int NOT NULL,
    RoleName nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    RoleNameBytes int NOT NULL,
    Description nvarchar(500) COLLATE Latin1_General_100_BIN2 NULL,
    DescriptionBytes int NULL,
    IsSystemRole bit NOT NULL,
    IsActive bit NOT NULL);
CREATE TABLE #SnapMigrations (
    MigrationId nvarchar(150) COLLATE Latin1_General_100_BIN2 NOT NULL PRIMARY KEY,
    MigrationIdBytes int NOT NULL,
    ProductVersion nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL,
    ProductVersionBytes int NOT NULL);

/* ------------------------------------------------------------------------------------------------
   2. Master data (fictional names; emails use the reserved .example domain; barcodes are EAN-13 in
      the in-store range 2xxxxxxxxxxxx so they cannot clash with real products scanned later)
   ------------------------------------------------------------------------------------------------ */
INSERT INTO #Cat (n, Name, Description, RequiresExpiryDate) VALUES
 (1, N'Đồ uống',               N'Nước suối, trà, nước ngọt, cà phê đóng chai/lon.', 1),
 (2, N'Sữa và chế phẩm từ sữa', N'Sữa tươi, sữa chua, sữa đặc, phô mai.', 1),
 (3, N'Bánh kẹo và snack',      N'Bánh quy, snack, kẹo, bánh mì đóng gói.', 1),
 (4, N'Gia vị và đồ khô',       N'Gạo, nước mắm, dầu ăn, mì gói, đường.', 1),
 (5, N'Hóa mỹ phẩm',            N'Chăm sóc cá nhân và vệ sinh nhà cửa. Hạn sử dụng không bắt buộc.', 0),
 (6, N'Đồ gia dụng',            N'Vật dụng gia đình. Hạn sử dụng không bắt buộc.', 0);

INSERT INTO #Sup (n, Name, ContactName, PhoneNumber, Email, Address, IsActive) VALUES
 (1, N'Công ty TNHH Đồ uống Phương Nam',      N'Nguyễn Văn Hải',  N'028 3812 4501', N'donhang@phuongnam-douong.example', N'12 Nguyễn Văn Linh, Quận 7, TP. Hồ Chí Minh', 1),
 (2, N'Công ty CP Sữa Đồng Xanh',             N'Trần Thị Mai',    N'028 3765 2290', N'banhang@dongxanh-sua.example',     N'45 Võ Văn Kiệt, Quận 6, TP. Hồ Chí Minh', 1),
 (3, N'Công ty TNHH Thực phẩm Hương Việt',    N'Lê Quốc Bảo',     N'028 3954 7713', N'kinhdoanh@huongviet-food.example', N'88 Trường Chinh, Tân Bình, TP. Hồ Chí Minh', 1),
 (4, N'Công ty TNHH Hóa mỹ phẩm Ánh Dương',   N'Phạm Ngọc Lan',   N'028 3620 1188', N'lienhe@anhduong-hmp.example',      N'21 Kinh Dương Vương, Bình Tân, TP. Hồ Chí Minh', 1),
 (5, N'Công ty TNHH Gia dụng Minh Phát',      N'Võ Minh Tuấn',    N'028 3710 5546', N'info@minhphat-giadung.example',    N'7 Lũy Bán Bích, Tân Phú, TP. Hồ Chí Minh', 0);

INSERT INTO #Prod (n, CatN, SKU, Barcode, Name, Description, UnitName, SellingPrice, UnitCost, IsActive, QtyKind) VALUES
 ( 1, 1, N'DEMO-DU-001', N'2008600000015', N'Nước suối đóng chai 500ml',            NULL, N'chai',  5000.00,   3500.00, 1, 2),
 ( 2, 1, N'DEMO-DU-002', N'2008600000022', N'Nước suối đóng chai 1,5L',             NULL, N'chai', 10000.00,   7000.00, 1, 1),
 ( 3, 1, N'DEMO-DU-003', N'2008600000039', N'Trà xanh đóng chai 455ml',             NULL, N'chai', 10000.00,   7500.00, 1, 1),
 ( 4, 1, N'DEMO-DU-004', N'2008600000046', N'Nước ngọt có ga lon 330ml',            NULL, N'lon',  10000.00,   7600.00, 1, 2),
 ( 5, 1, N'DEMO-DU-005', N'2008600000053', N'Cà phê sữa đóng lon 180ml',            NULL, N'lon',  14000.00,  10500.00, 1, 1),
 ( 6, 2, N'DEMO-SU-001', N'2008600000060', N'Sữa tươi tiệt trùng có đường 180ml',   NULL, N'hộp',   8000.00,   6200.00, 1, 2),
 ( 7, 2, N'DEMO-SU-002', N'2008600000077', N'Sữa tươi tiệt trùng không đường 1L',   NULL, N'hộp',  36000.00,  28500.00, 1, 1),
 ( 8, 2, N'DEMO-SU-003', N'2008600000084', N'Sữa chua ăn có đường 100g',            NULL, N'hộp',   7000.00,   5200.00, 1, 2),
 ( 9, 2, N'DEMO-SU-004', N'2008600000091', N'Sữa đặc có đường 380g',                NULL, N'lon',  26000.00,  20500.00, 1, 1),
 (10, 2, N'DEMO-SU-005', N'2008600000107', N'Phô mai miếng 120g (8 miếng)',         NULL, N'hộp',  38000.00,  30000.00, 1, 4),
 (11, 3, N'DEMO-BK-001', N'2008600000114', N'Bánh quy bơ hộp 300g',                 NULL, N'hộp',  55000.00,  42000.00, 1, 4),
 (12, 3, N'DEMO-BK-002', N'2008600000121', N'Snack khoai tây vị tự nhiên 52g',      NULL, N'gói',  12000.00,   8800.00, 1, 1),
 (13, 3, N'DEMO-BK-003', N'2008600000138', N'Kẹo dẻo trái cây 70g',                 NULL, N'gói',  15000.00,  11000.00, 1, 1),
 (14, 3, N'DEMO-BK-004', N'2008600000145', N'Bánh mì sandwich 280g',                N'Hạn sử dụng ngắn.', N'túi', 22000.00, 16500.00, 1, 4),
 (15, 3, N'DEMO-BK-005', N'2008600000152', N'Sô-cô-la sữa thanh 40g',               N'Ngừng kinh doanh (dữ liệu mẫu sản phẩm ngừng hoạt động).', N'thanh', 18000.00, 13500.00, 0, 1),
 (16, 4, N'DEMO-GV-001', N'2008600000169', N'Gạo thơm ST25 (bán theo kg)',          N'Bán theo cân, số lượng có phần thập phân.', N'kg', 32000.00, 25000.00, 1, 3),
 (17, 4, N'DEMO-GV-002', N'2008600000176', N'Nước mắm cá cơm 500ml',                NULL, N'chai', 42000.00,  33000.00, 1, 4),
 (18, 4, N'DEMO-GV-003', N'2008600000183', N'Dầu ăn đậu nành 1L',                   NULL, N'chai', 58000.00,  47000.00, 1, 4),
 (19, 4, N'DEMO-GV-004', N'2008600000190', N'Mì gói tôm chua cay 75g',              NULL, N'gói',   4500.00,   3300.00, 1, 2),
 (20, 4, N'DEMO-GV-005', N'2008600000206', N'Đường cát trắng 1kg',                  NULL, N'gói',  25000.00,  19500.00, 1, 4),
 (21, 5, N'DEMO-HM-001', N'2008600000213', N'Kem đánh răng 180g',                   NULL, N'tuýp', 35000.00,  26500.00, 1, 1),
 (22, 5, N'DEMO-HM-002', N'2008600000220', N'Dầu gội 650ml',                        NULL, N'chai',115000.00,  89000.00, 1, 4),
 (23, 5, N'DEMO-HM-003', N'2008600000237', N'Nước rửa chén 750g',                   NULL, N'chai', 32000.00,  24000.00, 1, 4),
 (24, 5, N'DEMO-HM-004', N'2008600000244', N'Bột giặt 3kg',                         NULL, N'túi', 165000.00, 129000.00, 1, 4),
 (25, 5, N'DEMO-HM-005', N'2008600000251', N'Giấy vệ sinh 10 cuộn',                 NULL, N'lốc',  75000.00,  58000.00, 1, 4),
 (26, 6, N'DEMO-GD-001', N'2008600000268', N'Túi đựng rác 3 cuộn',                  NULL, N'gói',  25000.00,  18000.00, 1, 4),
 (27, 6, N'DEMO-GD-002', N'2008600000275', N'Khăn giấy rút 180 tờ',                 NULL, N'gói',  18000.00,  13000.00, 1, 1),
 (28, 6, N'DEMO-GD-003', N'2008600000282', N'Pin AA (vỉ 4 viên)',                   NULL, N'vỉ',   32000.00,  23500.00, 1, 4),
 (29, 6, N'DEMO-GD-004', N'2008600000299', N'Hộp nhựa đựng thực phẩm 1L',           NULL, N'cái',  45000.00,  32000.00, 1, 4),
 (30, 6, N'DEMO-GD-005', N'2008600000305', N'Bóng đèn LED 9W',                      N'Ngừng kinh doanh (dữ liệu mẫu sản phẩm ngừng hoạt động).', N'cái', 39000.00, 28000.00, 0, 4);

-- Purchase orders (local store time, Asia/Ho_Chi_Minh). Statuses from PurchaseStatuses.
INSERT INTO #PO (n, SupN, Status, CreatedLocal) VALUES
 ( 1, 1, N'RECEIVED',  '2026-10-28T09:00:00'),
 ( 2, 2, N'RECEIVED',  '2026-10-28T09:30:00'),
 ( 3, 3, N'RECEIVED',  '2026-10-29T10:00:00'),
 ( 4, 4, N'RECEIVED',  '2026-10-29T14:00:00'),
 ( 5, 2, N'RECEIVED',  '2026-11-12T09:00:00'),
 ( 6, 3, N'RECEIVED',  '2026-11-13T09:00:00'),   -- partial receipt (noodles 80 of 120)
 ( 7, 1, N'RECEIVED',  '2026-11-20T10:00:00'),
 ( 8, 4, N'DRAFT',     '2026-11-28T15:00:00'),   -- has a DRAFT receiving
 ( 9, 2, N'DRAFT',     '2026-12-01T10:00:00'),   -- no receiving yet
 (10, 5, N'CANCELLED', '2026-10-26T10:00:00');   -- inactive supplier, cancelled before any receiving

INSERT INTO #POLine (n, PoN, ProdN, OrderedQuantity) VALUES
 ( 1, 1,  1,  96), ( 2, 1,  2,  48), ( 3, 1,  3,  48), ( 4, 1,  4,  48), ( 5, 1,  5,  48),
 ( 6, 2,  6,  96), ( 7, 2,  7,  24), ( 8, 2,  8,  80), ( 9, 2,  9,  24), (10, 2, 10,  20),
 (11, 3, 11,  24), (12, 3, 12,  60), (13, 3, 13,  40), (14, 3, 14,  30), (15, 3, 16, 100),
 (16, 3, 17,  30), (17, 3, 18,  30), (18, 3, 19, 120), (19, 3, 20,  40),
 (20, 4, 21,  36), (21, 4, 22,  20), (22, 4, 23,  36), (23, 4, 24,  15), (24, 4, 25,  30),
 (25, 4, 26,  40), (26, 4, 27,  60), (27, 4, 28,  30), (28, 4, 29,  20),
 (29, 5,  6,  48), (30, 5,  7,  24), (31, 5,  8,  60),
 (32, 6, 12,  60), (33, 6, 14,  40), (34, 6, 16, 100), (35, 6, 19, 120),
 (36, 7,  1,  96), (37, 7,  3,  48), (38, 7,  4,  48),
 (39, 8, 23,  24), (40, 8, 25,  30),
 (41, 9,  9,  24), (42, 9, 10,  20),
 (43,10, 26,  50), (44,10, 29,  30);

-- Receivings (statuses from ReceivingStatuses). Wave-2 receipts are confirmed before opening (07:00).
INSERT INTO #Rec (n, PoN, Status, CreatedLocal, ConfirmedLocal) VALUES
 (1, 1, N'CONFIRMED', '2026-10-30T08:30:00', '2026-10-30T10:15:00'),
 (2, 2, N'CONFIRMED', '2026-10-30T13:30:00', '2026-10-30T15:00:00'),
 (3, 3, N'CONFIRMED', '2026-10-31T08:00:00', '2026-10-31T09:45:00'),
 (4, 4, N'CONFIRMED', '2026-10-31T14:00:00', '2026-10-31T16:30:00'),
 (5, 5, N'CONFIRMED', '2026-11-14T06:10:00', '2026-11-14T06:45:00'),
 (6, 6, N'CONFIRMED', '2026-11-15T06:05:00', '2026-11-15T06:50:00'),
 (7, 7, N'CONFIRMED', '2026-11-22T06:00:00', '2026-11-22T06:40:00'),
 (8, 8, N'DRAFT',     '2026-11-29T16:00:00', NULL);

-- Lots. Expiry dates are store dates; NULL only in categories that do not require one.
INSERT INTO #Lot (n, RecN, PoLineN, LotCode, ExpiryDate, ReceivedQuantity) VALUES
 ( 1, 1,  1, N'PN-DU001-2610A', '2027-03-15',  48),
 ( 2, 1,  1, N'PN-DU001-2610B', '2027-06-30',  48),
 ( 3, 1,  2, N'PN-DU002-2610',  '2027-05-31',  48),
 ( 4, 1,  3, N'PN-DU003-2610',  '2027-04-30',  48),
 ( 5, 1,  4, N'PN-DU004-2610',  '2027-07-31',  48),
 ( 6, 1,  5, N'PN-DU005-2610',  '2027-02-28',  48),
 ( 7, 2,  6, N'DX-SU001-2610A', '2026-11-20',  48),
 ( 8, 2,  6, N'DX-SU001-2610B', '2027-01-10',  48),
 ( 9, 2,  7, N'DX-SU002-2610',  '2027-01-05',  24),
 (10, 2,  8, N'DX-SU003-2610A', '2026-11-15',  40),
 (11, 2,  8, N'DX-SU003-2610B', '2026-11-28',  40),
 (12, 2,  9, N'DX-SU004-2610',  '2027-08-01',  24),
 (13, 2, 10, N'DX-SU005-2610',  '2027-02-15',  20),
 (14, 3, 11, N'HV-BK001-2610',  '2027-06-30',  24),
 (15, 3, 12, N'HV-BK002-2610',  '2027-03-31',  60),
 (16, 3, 13, N'HV-BK003-2610',  '2027-05-31',  40),
 (17, 3, 14, N'HV-BK004-2610',  '2026-11-08',  30),
 (18, 3, 15, N'HV-GV001-2610A', '2027-05-01',  50),
 (19, 3, 15, N'HV-GV001-2610B', '2027-08-01',  50),
 (20, 3, 16, N'HV-GV002-2610',  '2028-01-01',  30),
 (21, 3, 17, N'HV-GV003-2610',  '2027-09-30',  30),
 (22, 3, 18, N'HV-GV004-2610',  '2027-04-30', 120),
 (23, 3, 19, N'HV-GV005-2610',  '2027-11-30',  40),
 (24, 4, 20, N'AD-HM001-2610',  '2028-06-30',  36),
 (25, 4, 21, N'AD-HM002-2610',  '2028-03-31',  20),
 (26, 4, 22, N'AD-HM003-2610',  NULL,          36),
 (27, 4, 23, N'AD-HM004-2610',  NULL,          15),
 (28, 4, 24, N'AD-HM005-2610',  NULL,          30),
 (29, 4, 25, N'AD-GD001-2610',  NULL,          40),
 (30, 4, 26, N'AD-GD002-2610',  NULL,          60),
 (31, 4, 27, N'AD-GD003-2610',  '2029-12-31',  30),
 (32, 4, 28, N'AD-GD004-2610',  NULL,          20),
 (33, 5, 29, N'DX-SU001-2611',  '2027-02-20',  48),
 (34, 5, 30, N'DX-SU002-2611',  '2027-01-25',  24),
 (35, 5, 31, N'DX-SU003-2611',  '2026-12-08',  60),
 (36, 6, 32, N'HV-BK002-2611',  '2027-05-15',  60),
 (37, 6, 33, N'HV-BK004-2611',  '2026-12-05',  40),
 (38, 6, 34, N'HV-GV001-2611',  '2027-10-01', 100),
 (39, 6, 35, N'HV-GV004-2611',  '2027-05-31',  80),
 (40, 7, 36, N'PN-DU001-2611',  '2027-09-30',  96),
 (41, 7, 37, N'PN-DU003-2611',  '2027-07-31',  48),
 (42, 7, 38, N'PN-DU004-2611',  '2027-08-31',  48),
 (43, 8, 39, N'AD-HM003-2611',  NULL,          24),
 (44, 8, 40, N'AD-HM005-2611',  NULL,          30);

/* ------------------------------------------------------------------------------------------------
   3. Main transaction
   ------------------------------------------------------------------------------------------------ */
DECLARE @ManagerUserId uniqueidentifier,
        @ManagerEmployeeId uniqueidentifier,
        @ManagerCount int,
        @NonEmpty int,
        @Failures nvarchar(2048);

BEGIN TRY
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
    BEGIN TRANSACTION;

    /* 3.1 Lock every business table for the whole transaction and require it to be empty. */
    SELECT @NonEmpty =
          (SELECT COUNT(*) FROM dbo.Categories           WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.Suppliers            WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.Products             WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.PurchaseOrders       WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.PurchaseOrderDetails WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.Receivings           WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.InventoryLots        WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.ReceivingDetails     WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.Inventory            WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.StockMovements       WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.SalesOrders          WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.SalesOrderLines      WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.SalesOrderLineLots   WITH (TABLOCKX, HOLDLOCK))
        + (SELECT COUNT(*) FROM dbo.Payments             WITH (TABLOCKX, HOLDLOCK));
    IF @NonEmpty <> 0
    BEGIN
        THROW 52010, N'STOP: business tables are not empty (demo data already loaded, or real data exists). Nothing was written; use 02_demo_data_verify.sql to inspect.', 1;
    END;

    /* 3.2 Protected tables: full snapshot (read with HOLDLOCK, kept until COMMIT/ROLLBACK), compared again
           before COMMIT with EXCEPT in both directions (check V23). Nothing is written to these tables. */
    INSERT INTO #SnapUsers (UserId, EmployeeId, Email, EmailBytes, PasswordHashSha256, IsActive, RoleId)
    SELECT u.UserId, u.EmployeeId, u.Email, DATALENGTH(u.Email), HASHBYTES('SHA2_256', u.PasswordHash), u.IsActive, u.RoleId
    FROM dbo.Users u WITH (HOLDLOCK);

    INSERT INTO #SnapEmployees (EmployeeId, FullName, FullNameBytes, IsActive, PhoneNumber, PhoneNumberBytes)
    SELECT e.EmployeeId, e.FullName, DATALENGTH(e.FullName), e.IsActive, e.PhoneNumber, DATALENGTH(e.PhoneNumber)
    FROM dbo.Employees e WITH (HOLDLOCK);

    INSERT INTO #SnapRoles (RoleId, RoleCode, RoleCodeBytes, RoleName, RoleNameBytes, Description, DescriptionBytes, IsSystemRole, IsActive)
    SELECT r.RoleId, r.RoleCode, DATALENGTH(r.RoleCode), r.RoleName, DATALENGTH(r.RoleName), r.Description, DATALENGTH(r.Description), r.IsSystemRole, r.IsActive
    FROM dbo.Roles r WITH (HOLDLOCK);

    INSERT INTO #SnapMigrations (MigrationId, MigrationIdBytes, ProductVersion, ProductVersionBytes)
    SELECT h.MigrationId, DATALENGTH(h.MigrationId), h.ProductVersion, DATALENGTH(h.ProductVersion)
    FROM dbo.[__EFMigrationsHistory] h WITH (HOLDLOCK);

    /* Baseline fingerprints (informational, same expression as 02_demo_data_verify.sql R0): SHA2_256 over a
       deterministic serialization of every column, rows ordered by primary key, NULL written as '~',
       text written as <byte length>:<value>, PasswordHash only as its own SHA2_256. Equal fingerprints
       strongly indicate unchanged rows; they are not used as the pass/fail check (V23 uses EXCEPT). */
    -- Fingerprints: one aggregate per statement (Msg 8711 fix, Tasks 8.6.8/8.6.9).
    --   * Each STRING_AGG ... WITHIN GROUP is alone in its statement and orders by a plain primary-key column.
    --     An ORDER BY with a COLLATE expression inside WITHIN GROUP raised Msg 8711 on SQL Server 2022.
    --     MigrationId is the primary key (unique under the database collation), so ORDER BY h.MigrationId is a
    --     total, deterministic order without COLLATE.
    --   * Row counts are computed in separate statements, so no other aggregate shares a scope with STRING_AGG.
    --   The same text is used in 01 (BASELINE) and 02 (CURRENT).
    DECLARE @FpUsersRows bigint, @FpUsersSha256 char(64),
            @FpEmployeesRows bigint, @FpEmployeesSha256 char(64),
            @FpRolesRows bigint, @FpRolesSha256 char(64),
            @FpMigrationsRows bigint, @FpMigrationsSha256 char(64);

    SELECT @FpUsersRows = COUNT_BIG(*) FROM dbo.Users;
    SELECT @FpUsersSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(CONVERT(char(36), u.UserId), N'|', CONVERT(char(36), u.EmployeeId), N'|', CONVERT(char(36), u.RoleId), N'|',
                      CONVERT(nchar(1), u.IsActive), N'|', DATALENGTH(u.Email), N':', u.Email, N'|',
                      CONVERT(char(64), HASHBYTES('SHA2_256', u.PasswordHash), 2))), NCHAR(10))
               WITHIN GROUP (ORDER BY u.UserId), N'')), 2)
    FROM dbo.Users u;

    SELECT @FpEmployeesRows = COUNT_BIG(*) FROM dbo.Employees;
    SELECT @FpEmployeesSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(CONVERT(char(36), e.EmployeeId), N'|',
                      CASE WHEN e.FullName IS NULL THEN N'~' ELSE CONCAT(DATALENGTH(e.FullName), N':', e.FullName) END, N'|',
                      CONVERT(nchar(1), e.IsActive), N'|',
                      CASE WHEN e.PhoneNumber IS NULL THEN N'~' ELSE CONCAT(DATALENGTH(e.PhoneNumber), N':', e.PhoneNumber) END)), NCHAR(10))
               WITHIN GROUP (ORDER BY e.EmployeeId), N'')), 2)
    FROM dbo.Employees e;

    SELECT @FpRolesRows = COUNT_BIG(*) FROM dbo.Roles;
    SELECT @FpRolesSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(CONVERT(char(36), r.RoleId), N'|', DATALENGTH(r.RoleCode), N':', r.RoleCode, N'|',
                      DATALENGTH(r.RoleName), N':', r.RoleName, N'|',
                      CASE WHEN r.Description IS NULL THEN N'~' ELSE CONCAT(DATALENGTH(r.Description), N':', r.Description) END, N'|',
                      CONVERT(nchar(1), r.IsSystemRole), N'|', CONVERT(nchar(1), r.IsActive))), NCHAR(10))
               WITHIN GROUP (ORDER BY r.RoleId), N'')), 2)
    FROM dbo.Roles r;

    SELECT @FpMigrationsRows = COUNT_BIG(*) FROM dbo.[__EFMigrationsHistory];
    SELECT @FpMigrationsSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(DATALENGTH(h.MigrationId), N':', h.MigrationId, N'|', DATALENGTH(h.ProductVersion), N':', h.ProductVersion)), NCHAR(10))
               WITHIN GROUP (ORDER BY h.MigrationId), N'')), 2)
    FROM dbo.[__EFMigrationsHistory] h;

    SELECT N'BASELINE' AS Snapshot, f.TableName, f.RowCnt, f.Sha256
    FROM (
        SELECT N'Users' AS TableName, @FpUsersRows AS RowCnt, @FpUsersSha256 AS Sha256
        UNION ALL SELECT N'Employees', @FpEmployeesRows, @FpEmployeesSha256
        UNION ALL SELECT N'Roles', @FpRolesRows, @FpRolesSha256
        UNION ALL SELECT N'__EFMigrationsHistory', @FpMigrationsRows, @FpMigrationsSha256) f
    ORDER BY f.TableName;

    /* 3.3 The single active MANAGER (active User, active Employee, active system role). */
    SELECT @ManagerCount = COUNT(*),
           @ManagerUserId = MIN(CONVERT(char(36), u.UserId)),
           @ManagerEmployeeId = MIN(CONVERT(char(36), e.EmployeeId))
    FROM dbo.Users u
    JOIN dbo.Roles r ON r.RoleId = u.RoleId
    JOIN dbo.Employees e ON e.EmployeeId = u.EmployeeId
    WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = N'MANAGER' COLLATE Latin1_General_100_BIN2 AND r.IsActive = 1 AND r.IsSystemRole = 1
      AND u.IsActive = 1 AND e.IsActive = 1;
    IF @ManagerCount <> 1
    BEGIN
        THROW 52011, N'STOP: expected exactly one active MANAGER account with an active Employee. Nothing was written.', 1;
    END;

    /* 3.4 Lot stock model for confirmed receivings (used by the sales simulation). */
    INSERT INTO #LotStock (LotId, LotN, ProdN, ExpiryDate, LotCreatedUtc, AvailableFromUtc, RequiresExpiry, Remaining)
    SELECT l.LotId, l.n, pl.ProdN, l.ExpiryDate,
           DATEADD(second, l.n, DATEADD(hour, -7, r.CreatedLocal)),
           DATEADD(hour, -7, r.ConfirmedLocal),
           c.RequiresExpiryDate,
           l.ReceivedQuantity
    FROM #Lot l
    JOIN #Rec r ON r.n = l.RecN
    JOIN #POLine pl ON pl.n = l.PoLineN
    JOIN #Prod p ON p.n = pl.ProdN
    JOIN #Cat c ON c.n = p.CatN
    WHERE r.Status = N'CONFIRMED';

    /* 3.5 Sales simulation: 2026-11-02 .. 2026-12-01, 07:00-21:00 store time.
           Deterministic pseudo-random sequence (LCG, seed 20261102). Mon-Wed 3, Thu-Fri 4, Sat-Sun 6 orders.
           A line is skipped when the product has no sellable stock; quantity is capped at sellable stock;
           an order without any line is not created. Allocation is FEFO over sellable lots only. */
    DECLARE @seed bigint = 20261102, @r int,
            @d int = 0, @day date, @dow int, @ordersToday int, @k int, @slot int, @minute int, @second int,
            @saleUtc datetime2(7), @soN int = 0, @lineN int = 0, @allocN int = 0,
            @lineCount int, @li int, @attempt int, @pick int, @prodN int, @qtyKind tinyint,
            @price decimal(18,2), @want decimal(18,3), @avail decimal(18,3), @need decimal(18,3),
            @take decimal(18,3), @lotId uniqueidentifier, @linesInOrder int,
            @activeCount int = (SELECT COUNT(*) FROM #Prod WHERE IsActive = 1);

    WHILE @d < 30
    BEGIN
        SET @day = DATEADD(day, @d, CONVERT(date, '2026-11-02'));     -- 2026-11-02 is a Monday
        SET @dow = @d % 7;                                              -- 0 = Monday (independent of DATEFIRST)
        SET @ordersToday = CASE WHEN @dow IN (0, 1, 2) THEN 3 WHEN @dow IN (3, 4) THEN 4 ELSE 6 END;
        SET @slot = 840 / @ordersToday;                                 -- 14 opening hours split into slots
        SET @k = 0;
        WHILE @k < @ordersToday
        BEGIN
            SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
            SET @minute = 420 + @k * @slot + @r % (@slot - 10);         -- strictly increasing, before 21:00
            SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
            SET @second = @r % 60;
            SET @saleUtc = DATEADD(hour, -7, DATEADD(second, @second, DATEADD(minute, @minute, CONVERT(datetime2(7), @day))));

            SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
            SET @lineCount = CASE WHEN @r % 10 = 0 THEN 5 ELSE 1 + @r % 4 END;
            SET @linesInOrder = 0;
            DELETE FROM #Picked;
            SET @li = 0;
            WHILE @li < @lineCount
            BEGIN
                SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
                SET @pick = @r % @activeCount;
                SET @attempt = 0;
                SET @prodN = NULL;
                WHILE @attempt < @activeCount AND @prodN IS NULL
                BEGIN
                    SELECT @prodN = a.n
                    FROM (SELECT p.n, ROW_NUMBER() OVER (ORDER BY p.n) - 1 AS idx FROM #Prod p WHERE p.IsActive = 1) a
                    WHERE a.idx = (@pick + @attempt) % @activeCount
                      AND NOT EXISTS (SELECT 1 FROM #Picked x WHERE x.ProdN = a.n);
                    SET @attempt = @attempt + 1;
                END;

                IF @prodN IS NOT NULL
                BEGIN
                    INSERT INTO #Picked (ProdN) VALUES (@prodN);
                    SELECT @qtyKind = p.QtyKind, @price = p.SellingPrice FROM #Prod p WHERE p.n = @prodN;
                    SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
                    SET @want = CASE @qtyKind
                                    WHEN 1 THEN CONVERT(decimal(18,3), 1 + @r % 3)
                                    WHEN 2 THEN CONVERT(decimal(18,3), 1 + @r % 6)
                                    WHEN 3 THEN CASE @r % 4 WHEN 0 THEN 1.000 WHEN 1 THEN 2.000 WHEN 2 THEN 2.500 ELSE 5.000 END
                                    ELSE 1.000 END;

                    SELECT @avail = COALESCE(SUM(s.Remaining), 0)
                    FROM #LotStock s
                    WHERE s.ProdN = @prodN AND s.Remaining > 0 AND s.AvailableFromUtc < @saleUtc
                      AND (s.ExpiryDate >= @day OR (s.ExpiryDate IS NULL AND s.RequiresExpiry = 0));

                    IF @avail > 0
                    BEGIN
                        IF @want > @avail SET @want = @avail;
                        SET @lineN = @lineN + 1;
                        SET @linesInOrder = @linesInOrder + 1;
                        INSERT INTO #SOLine (n, SoN, ProdN, Quantity, UnitPrice, LineTotal)
                        VALUES (@lineN, @soN + 1, @prodN, @want, @price, ROUND(@want * @price, 2));

                        SET @need = @want;
                        WHILE @need > 0
                        BEGIN
                            SET @lotId = NULL;
                            SELECT TOP (1) @lotId = s.LotId,
                                           @take = CASE WHEN s.Remaining < @need THEN s.Remaining ELSE @need END
                            FROM #LotStock s
                            WHERE s.ProdN = @prodN AND s.Remaining > 0 AND s.AvailableFromUtc < @saleUtc
                              AND (s.ExpiryDate >= @day OR (s.ExpiryDate IS NULL AND s.RequiresExpiry = 0))
                            ORDER BY CASE WHEN s.ExpiryDate IS NULL THEN 1 ELSE 0 END, s.ExpiryDate, s.LotCreatedUtc, s.LotId;
                            IF @lotId IS NULL
                            BEGIN
                                THROW 52050, N'Internal error: FEFO allocation ran out of sellable stock. Rolled back.', 1;
                            END;
                            SET @allocN = @allocN + 1;
                            INSERT INTO #Alloc (n, LineN, LotId, Quantity, CreatedUtc) VALUES (@allocN, @lineN, @lotId, @take, @saleUtc);
                            UPDATE #LotStock SET Remaining = Remaining - @take WHERE LotId = @lotId;
                            SET @need = @need - @take;
                        END;
                    END;
                END;
                SET @li = @li + 1;
            END;

            IF @linesInOrder > 0
            BEGIN
                SET @soN = @soN + 1;
                SET @seed = (@seed * 1103515245 + 12345) % 2147483648; SET @r = CONVERT(int, @seed / 65536);
                INSERT INTO #SO (n, CreatedUtc, PaymentMethod, Subtotal)
                SELECT @soN, @saleUtc, CASE WHEN @r % 10 < 6 THEN N'CASH' ELSE N'QR' END, SUM(l.LineTotal)
                FROM #SOLine l WHERE l.SoN = @soN;
            END;
            SET @k = @k + 1;
        END;
        SET @d = @d + 1;
    END;

    /* 3.6 Inserts, in foreign-key order. */
    INSERT INTO dbo.Categories (CategoryId, Name, Description, IsActive, RequiresExpiryDate)
    SELECT c.CategoryId, c.Name, c.Description, 1, c.RequiresExpiryDate FROM #Cat c;

    INSERT INTO dbo.Suppliers (SupplierId, Name, ContactName, PhoneNumber, Email, Address, IsActive)
    SELECT s.SupplierId, s.Name, s.ContactName, s.PhoneNumber, s.Email, s.Address, s.IsActive FROM #Sup s;

    INSERT INTO dbo.Products (ProductId, CategoryId, SKU, Barcode, Name, Description, SellingPrice, IsActive, UnitName)
    SELECT p.ProductId, c.CategoryId, p.SKU, p.Barcode, p.Name, p.Description, p.SellingPrice, p.IsActive, p.UnitName
    FROM #Prod p JOIN #Cat c ON c.n = p.CatN;

    INSERT INTO dbo.PurchaseOrders (PurchaseId, SupplierId, SupplierNameSnapshot, Status, TotalAmount, CreatedBy, CreatedAt, Version)
    SELECT po.PurchaseId, s.SupplierId, s.Name, po.Status,
           (SELECT SUM(ROUND(pl.OrderedQuantity * p.UnitCost, 2)) FROM #POLine pl JOIN #Prod p ON p.n = pl.ProdN WHERE pl.PoN = po.n),
           @ManagerUserId, DATEADD(hour, -7, po.CreatedLocal), po.VersionId
    FROM #PO po JOIN #Sup s ON s.n = po.SupN;

    INSERT INTO dbo.PurchaseOrderDetails (PurchaseLineId, PurchaseId, ProductId, ProductNameSnapshot, SKUSnapshot, OrderedQuantity, UnitCost, LineTotal)
    SELECT pl.PurchaseLineId, po.PurchaseId, p.ProductId, p.Name, p.SKU, pl.OrderedQuantity, p.UnitCost,
           ROUND(pl.OrderedQuantity * p.UnitCost, 2)
    FROM #POLine pl JOIN #PO po ON po.n = pl.PoN JOIN #Prod p ON p.n = pl.ProdN;

    INSERT INTO dbo.Receivings (ReceivingId, PurchaseId, Status, CreatedBy, CreatedAt, ConfirmedBy, ConfirmedAt, Version)
    SELECT r.ReceivingId, po.PurchaseId, r.Status, @ManagerUserId, DATEADD(hour, -7, r.CreatedLocal),
           CASE WHEN r.Status = N'CONFIRMED' THEN @ManagerUserId END,
           CASE WHEN r.Status = N'CONFIRMED' THEN DATEADD(hour, -7, r.ConfirmedLocal) END,
           r.VersionId
    FROM #Rec r JOIN #PO po ON po.n = r.PoN;

    INSERT INTO dbo.InventoryLots (LotId, ProductId, SupplierId, LotCode, ExpiryDate, CreatedAt)
    SELECT l.LotId, p.ProductId, s.SupplierId, l.LotCode, l.ExpiryDate,
           DATEADD(second, l.n, DATEADD(hour, -7, r.CreatedLocal))
    FROM #Lot l
    JOIN #Rec r ON r.n = l.RecN
    JOIN #POLine pl ON pl.n = l.PoLineN
    JOIN #Prod p ON p.n = pl.ProdN
    JOIN #PO po ON po.n = r.PoN
    JOIN #Sup s ON s.n = po.SupN;

    INSERT INTO dbo.ReceivingDetails (ReceivingLineId, ReceivingId, PurchaseLineId, ReceivedQuantity, LotId)
    SELECT l.ReceivingLineId, r.ReceivingId, pl.PurchaseLineId, l.ReceivedQuantity, l.LotId
    FROM #Lot l JOIN #Rec r ON r.n = l.RecN JOIN #POLine pl ON pl.n = l.PoLineN;

    INSERT INTO dbo.Inventory (InventoryId, ProductId, QuantityOnHand, UpdatedAt, Version, LotId)
    SELECT l.InventoryId, p.ProductId, s.Remaining,
           COALESCE((SELECT MAX(a.CreatedUtc) FROM #Alloc a WHERE a.LotId = l.LotId), s.AvailableFromUtc),
           l.InventoryVersion, l.LotId
    FROM #Lot l
    JOIN #LotStock s ON s.LotId = l.LotId
    JOIN #Prod p ON p.n = s.ProdN;

    INSERT INTO dbo.StockMovements (StockMovementId, ProductId, ReceivingId, QuantityChange, CreatedBy, CreatedAt, LotId, MovementType, SalesOrderId)
    SELECT l.ReceiptMovementId, p.ProductId, r.ReceivingId, l.ReceivedQuantity, @ManagerUserId,
           DATEADD(hour, -7, r.ConfirmedLocal), l.LotId, N'RECEIPT', NULL
    FROM #Lot l
    JOIN #Rec r ON r.n = l.RecN
    JOIN #POLine pl ON pl.n = l.PoLineN
    JOIN #Prod p ON p.n = pl.ProdN
    WHERE r.Status = N'CONFIRMED';

    INSERT INTO dbo.SalesOrders (SalesOrderId, OrderCode, EmployeeId, CreatedAt, Subtotal, TotalAmount, Status)
    SELECT so.SalesOrderId, N'BM-' + LOWER(REPLACE(CONVERT(char(36), so.SalesOrderId), '-', '')),
           @ManagerEmployeeId, so.CreatedUtc, so.Subtotal, so.Subtotal, N'COMPLETED'
    FROM #SO so;

    INSERT INTO dbo.SalesOrderLines (SalesOrderLineId, SalesOrderId, ProductId, SKUSnapshot, ProductNameSnapshot, UnitNameSnapshot, Quantity, UnitPrice, LineTotal)
    SELECT l.SalesOrderLineId, so.SalesOrderId, p.ProductId, p.SKU, p.Name, p.UnitName, l.Quantity, l.UnitPrice, l.LineTotal
    FROM #SOLine l JOIN #SO so ON so.n = l.SoN JOIN #Prod p ON p.n = l.ProdN;

    INSERT INTO dbo.SalesOrderLineLots (SalesOrderLineLotId, SalesOrderLineId, LotId, Quantity)
    SELECT a.SalesOrderLineLotId, l.SalesOrderLineId, a.LotId, a.Quantity
    FROM #Alloc a JOIN #SOLine l ON l.n = a.LineN;

    INSERT INTO dbo.Payments (PaymentId, SalesOrderId, PaymentMethod, Amount, PaidAt, ConfirmedByEmployeeId)
    SELECT so.PaymentId, so.SalesOrderId, so.PaymentMethod, so.Subtotal, so.CreatedUtc, @ManagerEmployeeId
    FROM #SO so;

    INSERT INTO dbo.StockMovements (StockMovementId, ProductId, ReceivingId, QuantityChange, CreatedBy, CreatedAt, LotId, MovementType, SalesOrderId)
    SELECT a.SaleMovementId, p.ProductId, NULL, a.Quantity, @ManagerUserId, a.CreatedUtc, a.LotId, N'SALE', so.SalesOrderId
    FROM #Alloc a
    JOIN #SOLine l ON l.n = a.LineN
    JOIN #SO so ON so.n = l.SoN
    JOIN #Prod p ON p.n = l.ProdN;

    /* 3.7 Business checks on the inserted rows (same checks as 02_demo_data_verify.sql). */
    -- V01 sales line totals
    INSERT INTO #Check SELECT 'V01', N'SalesOrderLines.LineTotal = ROUND(Quantity * UnitPrice, 2)', COUNT(*)
    FROM dbo.SalesOrderLines WHERE LineTotal <> ROUND(Quantity * UnitPrice, 2);

    -- V02 order totals and status
    INSERT INTO #Check SELECT 'V02', N'SalesOrders: Subtotal = sum of lines, TotalAmount = Subtotal, COMPLETED, has lines', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE so.Status <> N'COMPLETED' OR so.TotalAmount <> so.Subtotal
       OR so.Subtotal <> COALESCE((SELECT SUM(l.LineTotal) FROM dbo.SalesOrderLines l WHERE l.SalesOrderId = so.SalesOrderId), -1);

    -- V03 exactly one payment per order
    INSERT INTO #Check SELECT 'V03', N'Each SalesOrder has exactly one Payment', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE (SELECT COUNT(*) FROM dbo.Payments p WHERE p.SalesOrderId = so.SalesOrderId) <> 1;

    -- V04 payment amount, method, time and confirmer
    INSERT INTO #Check SELECT 'V04', N'Payment.Amount = TotalAmount, CASH/QR, PaidAt = CreatedAt, confirmer = seller', COUNT(*)
    FROM dbo.Payments p JOIN dbo.SalesOrders so ON so.SalesOrderId = p.SalesOrderId
    WHERE p.Amount <> so.TotalAmount OR p.PaymentMethod NOT IN (N'CASH', N'QR')
       OR p.PaidAt <> so.CreatedAt OR p.ConfirmedByEmployeeId <> so.EmployeeId;

    -- V05 lot allocation covers each line exactly, same product
    INSERT INTO #Check SELECT 'V05', N'SalesOrderLineLots sum = line quantity and lots belong to the line product', COUNT(*)
    FROM (
        SELECT l.SalesOrderLineId FROM dbo.SalesOrderLines l
        WHERE l.Quantity <> COALESCE((SELECT SUM(x.Quantity) FROM dbo.SalesOrderLineLots x WHERE x.SalesOrderLineId = l.SalesOrderLineId), 0)
        UNION ALL
        SELECT x.SalesOrderLineId FROM dbo.SalesOrderLineLots x
        JOIN dbo.SalesOrderLines l ON l.SalesOrderLineId = x.SalesOrderLineId
        JOIN dbo.InventoryLots lot ON lot.LotId = x.LotId
        WHERE lot.ProductId <> l.ProductId) v;

    -- V06 SALE movements <-> lot allocations, by actual cardinality (GROUP BY / COUNT / SUM).
    --   No database constraint makes (SalesOrderId, LotId) unique in SalesOrderLineLots: the unique index is
    --   (SalesOrderLineId, LotId) and the FK to InventoryLots is on LotId only, so two lines of different
    --   products in one order could reference the same lot. Allocations are therefore aggregated per
    --   (SalesOrderId, LotId) with SUM(Quantity). Each aggregated key must have exactly one SALE movement
    --   (COUNT = 1, so a duplicate counts even when all its columns are identical); every SALE movement key
    --   must have an allocation; the movement must carry the lot's ProductId, the summed quantity, the
    --   order time and no ReceivingId; every line using the lot must be of the lot's product.
    ;WITH AllocAgg AS (
        SELECT so.SalesOrderId, x.LotId, lot.ProductId AS LotProductId, so.CreatedAt,
               SUM(x.Quantity) AS Qty,
               COUNT(*) AS AllocRows,
               SUM(CASE WHEN l.ProductId = lot.ProductId THEN 0 ELSE 1 END) AS RowsOfOtherProduct
        FROM dbo.SalesOrderLineLots x
        JOIN dbo.SalesOrderLines l ON l.SalesOrderLineId = x.SalesOrderLineId
        JOIN dbo.SalesOrders so ON so.SalesOrderId = l.SalesOrderId
        JOIN dbo.InventoryLots lot ON lot.LotId = x.LotId
        GROUP BY so.SalesOrderId, x.LotId, lot.ProductId, so.CreatedAt),
    SaleMoves AS (
        SELECT m.SalesOrderId, m.LotId, m.ProductId, m.QuantityChange, m.CreatedAt, m.ReceivingId
        FROM dbo.StockMovements m WHERE m.MovementType = N'SALE'),
    SaleKeys AS (
        SELECT s.SalesOrderId, s.LotId, COUNT(*) AS N FROM SaleMoves s GROUP BY s.SalesOrderId, s.LotId)
    INSERT INTO #Check
    SELECT 'V06', N'SALE movement <-> allocations summed per (SalesOrderId, LotId): exactly 1 movement, same ProductId/total quantity/time, no extras or duplicates',
          (SELECT COUNT(*) FROM AllocAgg a WHERE a.RowsOfOtherProduct > 0)
        + (SELECT COUNT(*) FROM AllocAgg a LEFT JOIN SaleKeys sk ON sk.SalesOrderId = a.SalesOrderId AND sk.LotId = a.LotId
           WHERE sk.N IS NULL OR sk.N <> 1)
        + (SELECT COUNT(*) FROM SaleKeys sk LEFT JOIN AllocAgg a ON a.SalesOrderId = sk.SalesOrderId AND a.LotId = sk.LotId
           WHERE a.SalesOrderId IS NULL)
        + (SELECT COUNT(*) FROM SaleKeys sk WHERE sk.N > 1)
        + (SELECT COUNT(*) FROM AllocAgg a JOIN SaleMoves m ON m.SalesOrderId = a.SalesOrderId AND m.LotId = a.LotId
           WHERE m.ProductId <> a.LotProductId OR m.QuantityChange <> a.Qty OR m.CreatedAt <> a.CreatedAt
              OR m.ReceivingId IS NOT NULL)
        + (SELECT COUNT(*) FROM SaleMoves m WHERE m.SalesOrderId IS NULL OR m.LotId IS NULL);

    -- V07 RECEIPT movements <-> confirmed receiving lots, by actual cardinality (GROUP BY / COUNT):
    --   each (ReceivingId, LotId) of a CONFIRMED receiving has exactly one RECEIPT movement; no extra or
    --   duplicated RECEIPT movement; none for a receiving that is missing or not CONFIRMED; values must match
    --   (QuantityChange = received quantity, CreatedAt = ConfirmedAt, ProductId = lot product, no SalesOrderId).
    ;WITH Expected AS (
        SELECT r.ReceivingId, rd.LotId, r.ConfirmedAt, SUM(rd.ReceivedQuantity) AS Qty
        FROM dbo.ReceivingDetails rd JOIN dbo.Receivings r ON r.ReceivingId = rd.ReceivingId
        WHERE r.Status = N'CONFIRMED'
        GROUP BY r.ReceivingId, rd.LotId, r.ConfirmedAt),
    ReceiptMoves AS (
        SELECT m.ReceivingId, m.LotId, m.ProductId, m.QuantityChange, m.CreatedAt, m.SalesOrderId
        FROM dbo.StockMovements m WHERE m.MovementType = N'RECEIPT'),
    ReceiptKeys AS (
        SELECT rm.ReceivingId, rm.LotId, COUNT(*) AS N FROM ReceiptMoves rm GROUP BY rm.ReceivingId, rm.LotId)
    INSERT INTO #Check
    SELECT 'V07', N'RECEIPT movement <-> confirmed receiving lot: exactly 1:1 per (ReceivingId, LotId), same quantity/time/product, no extras',
          (SELECT COUNT(*) FROM Expected e LEFT JOIN ReceiptKeys k ON k.ReceivingId = e.ReceivingId AND k.LotId = e.LotId
           WHERE k.N IS NULL OR k.N <> 1)
        + (SELECT COUNT(*) FROM ReceiptKeys k LEFT JOIN Expected e ON e.ReceivingId = k.ReceivingId AND e.LotId = k.LotId
           WHERE e.ReceivingId IS NULL)
        + (SELECT COUNT(*) FROM ReceiptKeys k WHERE k.N > 1)
        + (SELECT COUNT(*) FROM ReceiptMoves m LEFT JOIN dbo.Receivings r ON r.ReceivingId = m.ReceivingId
           WHERE r.ReceivingId IS NULL OR r.Status <> N'CONFIRMED')
        + (SELECT COUNT(*) FROM Expected e
           JOIN ReceiptMoves m ON m.ReceivingId = e.ReceivingId AND m.LotId = e.LotId
           JOIN dbo.InventoryLots lot ON lot.LotId = e.LotId
           WHERE m.QuantityChange <> e.Qty OR m.CreatedAt <> e.ConfirmedAt OR m.ProductId <> lot.ProductId
              OR m.SalesOrderId IS NOT NULL)
        + (SELECT COUNT(*) FROM Expected e WHERE e.LotId IS NULL);

    -- V08 running balance per lot never negative (receipts before sales at the same instant)
    INSERT INTO #Check SELECT 'V08', N'Running stock per lot is never negative', COUNT(*)
    FROM (
        SELECT SUM(CASE m.MovementType WHEN N'RECEIPT' THEN m.QuantityChange ELSE -m.QuantityChange END)
                   OVER (PARTITION BY m.LotId ORDER BY m.CreatedAt, CASE m.MovementType WHEN N'RECEIPT' THEN 0 ELSE 1 END, m.StockMovementId
                         ROWS UNBOUNDED PRECEDING) AS Running
        FROM dbo.StockMovements m) b
    WHERE b.Running < 0;

    -- V09 Inventory = receipts - sales, one row per received lot, no legacy rows
    INSERT INTO #Check SELECT 'V09', N'Inventory.QuantityOnHand = RECEIPT - SALE per lot; one row per received lot; no LotId NULL rows', COUNT(*)
    FROM (
        SELECT i.InventoryId AS Id FROM dbo.Inventory i WHERE i.LotId IS NULL OR i.QuantityOnHand < 0
        UNION ALL
        SELECT i.InventoryId FROM dbo.Inventory i
        WHERE i.LotId IS NOT NULL AND i.QuantityOnHand <>
              COALESCE((SELECT SUM(CASE m.MovementType WHEN N'RECEIPT' THEN m.QuantityChange ELSE -m.QuantityChange END)
                        FROM dbo.StockMovements m WHERE m.LotId = i.LotId), -1)
        UNION ALL
        SELECT x.LotId FROM (SELECT DISTINCT m.LotId FROM dbo.StockMovements m WHERE m.LotId IS NOT NULL) x
        WHERE (SELECT COUNT(*) FROM dbo.Inventory i WHERE i.LotId = x.LotId) <> 1) v;

    -- V10 product total = sum of its lot balances
    INSERT INTO #Check SELECT 'V10', N'Per product: SUM(Inventory) = SUM(RECEIPT) - SUM(SALE)', COUNT(*)
    FROM dbo.Products p
    WHERE COALESCE((SELECT SUM(i.QuantityOnHand) FROM dbo.Inventory i WHERE i.ProductId = p.ProductId), 0)
       <> COALESCE((SELECT SUM(CASE m.MovementType WHEN N'RECEIPT' THEN m.QuantityChange ELSE -m.QuantityChange END)
                    FROM dbo.StockMovements m WHERE m.ProductId = p.ProductId), 0);

    -- V11 no sale from an expired lot, or from a lot without expiry in a category that requires one
    INSERT INTO #Check SELECT 'V11', N'No SALE from a lot that was not sellable on the store date of the sale', COUNT(*)
    FROM dbo.StockMovements m
    JOIN dbo.InventoryLots lot ON lot.LotId = m.LotId
    JOIN dbo.Products p ON p.ProductId = lot.ProductId
    JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
    WHERE m.MovementType = N'SALE'
      AND ((lot.ExpiryDate IS NOT NULL AND lot.ExpiryDate < CONVERT(date, DATEADD(hour, 7, m.CreatedAt)))
           OR (lot.ExpiryDate IS NULL AND c.RequiresExpiryDate = 1));

    -- V12 a lot is sold only after its receiving was confirmed
    INSERT INTO #Check SELECT 'V12', N'No SALE before (or without) the confirmed receipt of its lot', COUNT(*)
    FROM dbo.StockMovements m
    WHERE m.MovementType = N'SALE'
      AND NOT EXISTS (SELECT 1 FROM dbo.StockMovements rcp
                      WHERE rcp.MovementType = N'RECEIPT' AND rcp.LotId = m.LotId AND rcp.CreatedAt < m.CreatedAt);

    -- V13 FEFO: every sellable lot ranked before the last lot used by a line was fully consumed by that line
    ;WITH LotReceipt AS (
        SELECT rd.LotId, SUM(rd.ReceivedQuantity) AS Qty, MIN(r.ConfirmedAt) AS AvailableFrom
        FROM dbo.ReceivingDetails rd JOIN dbo.Receivings r ON r.ReceivingId = rd.ReceivingId
        WHERE r.Status = N'CONFIRMED' AND rd.LotId IS NOT NULL
        GROUP BY rd.LotId),
    AllocTime AS (
        SELECT x.LotId, x.Quantity, so.CreatedAt
        FROM dbo.SalesOrderLineLots x
        JOIN dbo.SalesOrderLines l ON l.SalesOrderLineId = x.SalesOrderLineId
        JOIN dbo.SalesOrders so ON so.SalesOrderId = l.SalesOrderId),
    Candidate AS (
        SELECT l.SalesOrderLineId, lot.LotId, lot.ExpiryDate, lot.CreatedAt AS LotCreatedAt,
               lr.Qty - COALESCE((SELECT SUM(a.Quantity) FROM AllocTime a WHERE a.LotId = lot.LotId AND a.CreatedAt < so.CreatedAt), 0) AS StockBefore,
               COALESCE((SELECT SUM(x.Quantity) FROM dbo.SalesOrderLineLots x WHERE x.SalesOrderLineId = l.SalesOrderLineId AND x.LotId = lot.LotId), 0) AS Taken
        FROM dbo.SalesOrderLines l
        JOIN dbo.SalesOrders so ON so.SalesOrderId = l.SalesOrderId
        JOIN dbo.Products p ON p.ProductId = l.ProductId
        JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
        JOIN dbo.InventoryLots lot ON lot.ProductId = l.ProductId
        JOIN LotReceipt lr ON lr.LotId = lot.LotId AND lr.AvailableFrom < so.CreatedAt
        WHERE lot.ExpiryDate >= CONVERT(date, DATEADD(hour, 7, so.CreatedAt))
           OR (lot.ExpiryDate IS NULL AND c.RequiresExpiryDate = 0)),
    Ranked AS (
        SELECT cd.SalesOrderLineId, cd.StockBefore, cd.Taken,
               ROW_NUMBER() OVER (PARTITION BY cd.SalesOrderLineId
                                  ORDER BY CASE WHEN cd.ExpiryDate IS NULL THEN 1 ELSE 0 END, cd.ExpiryDate, cd.LotCreatedAt, cd.LotId) AS Rk
        FROM Candidate cd WHERE cd.StockBefore > 0),
    LastUsed AS (
        SELECT rk.SalesOrderLineId, MAX(rk.Rk) AS MaxRk FROM Ranked rk WHERE rk.Taken > 0 GROUP BY rk.SalesOrderLineId)
    INSERT INTO #Check
    SELECT 'V13', N'FEFO: lots earlier in FEFO order than the last lot used were fully consumed', COUNT(*)
    FROM Ranked rk JOIN LastUsed u ON u.SalesOrderLineId = rk.SalesOrderLineId
    WHERE rk.Rk < u.MaxRk AND rk.Taken <> rk.StockBefore;

    -- V14 FEFO is unambiguous: no two lots of a product share (ExpiryDate, CreatedAt)
    INSERT INTO #Check SELECT 'V14', N'No FEFO ties between lots of the same product', COUNT(*)
    FROM (SELECT lot.ProductId FROM dbo.InventoryLots lot
          GROUP BY lot.ProductId, lot.ExpiryDate, lot.CreatedAt HAVING COUNT(*) > 1) v;

    -- V15 purchase orders: totals, snapshots, status vs receivings
    INSERT INTO #Check SELECT 'V15', N'PurchaseOrders/Details: totals, snapshots and status consistent with receivings', COUNT(*)
    FROM (
        SELECT d.PurchaseLineId AS Id FROM dbo.PurchaseOrderDetails d JOIN dbo.Products p ON p.ProductId = d.ProductId
        WHERE d.LineTotal <> ROUND(d.OrderedQuantity * d.UnitCost, 2) OR d.OrderedQuantity <= 0 OR d.UnitCost < 0
           OR d.ProductNameSnapshot <> p.Name OR d.SKUSnapshot <> p.SKU
        UNION ALL
        SELECT po.PurchaseId FROM dbo.PurchaseOrders po JOIN dbo.Suppliers s ON s.SupplierId = po.SupplierId
        WHERE po.SupplierNameSnapshot <> s.Name
           OR po.TotalAmount <> COALESCE((SELECT SUM(d.LineTotal) FROM dbo.PurchaseOrderDetails d WHERE d.PurchaseId = po.PurchaseId), -1)
           OR (po.Status = N'RECEIVED'  AND (SELECT COUNT(*) FROM dbo.Receivings r WHERE r.PurchaseId = po.PurchaseId AND r.Status = N'CONFIRMED') <> 1)
           OR (po.Status = N'DRAFT'     AND EXISTS (SELECT 1 FROM dbo.Receivings r WHERE r.PurchaseId = po.PurchaseId AND r.Status = N'CONFIRMED'))
           OR (po.Status = N'CANCELLED' AND EXISTS (SELECT 1 FROM dbo.Receivings r WHERE r.PurchaseId = po.PurchaseId AND r.Status <> N'CANCELLED'))) v;

    -- V16 receivings and lots
    INSERT INTO #Check SELECT 'V16', N'Receivings/Details/Lots: quantities, PO/lot links, confirm fields, expiry policy', COUNT(*)
    FROM (
        SELECT d.PurchaseLineId AS Id FROM dbo.PurchaseOrderDetails d
        WHERE d.OrderedQuantity < (SELECT COALESCE(SUM(rd.ReceivedQuantity), 0) FROM dbo.ReceivingDetails rd
                                   JOIN dbo.Receivings r ON r.ReceivingId = rd.ReceivingId
                                   WHERE rd.PurchaseLineId = d.PurchaseLineId AND r.Status <> N'CANCELLED')
        UNION ALL
        SELECT rd.ReceivingLineId FROM dbo.ReceivingDetails rd
        JOIN dbo.Receivings r ON r.ReceivingId = rd.ReceivingId
        JOIN dbo.PurchaseOrders po ON po.PurchaseId = r.PurchaseId
        JOIN dbo.PurchaseOrderDetails d ON d.PurchaseLineId = rd.PurchaseLineId
        LEFT JOIN dbo.InventoryLots lot ON lot.LotId = rd.LotId
        JOIN dbo.Products p ON p.ProductId = d.ProductId
        JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
        WHERE d.PurchaseId <> r.PurchaseId OR rd.ReceivedQuantity <= 0 OR lot.LotId IS NULL
           OR lot.ProductId <> d.ProductId OR lot.SupplierId <> po.SupplierId
           OR (c.RequiresExpiryDate = 1 AND lot.ExpiryDate IS NULL)
           OR (r.Status = N'CONFIRMED' AND lot.ExpiryDate < CONVERT(date, DATEADD(hour, 7, r.ConfirmedAt)))
        UNION ALL
        SELECT r.ReceivingId FROM dbo.Receivings r JOIN dbo.PurchaseOrders po ON po.PurchaseId = r.PurchaseId
        WHERE (r.Status = N'CONFIRMED' AND (r.ConfirmedAt IS NULL OR r.ConfirmedBy IS NULL OR r.ConfirmedAt < r.CreatedAt))
           OR (r.Status <> N'CONFIRMED' AND (r.ConfirmedAt IS NOT NULL OR r.ConfirmedBy IS NOT NULL))
           OR r.CreatedAt < po.CreatedAt
           OR NOT EXISTS (SELECT 1 FROM dbo.ReceivingDetails rd WHERE rd.ReceivingId = r.ReceivingId)
        UNION ALL
        SELECT lot.LotId FROM dbo.InventoryLots lot
        WHERE NOT EXISTS (SELECT 1 FROM dbo.ReceivingDetails rd WHERE rd.LotId = lot.LotId)) v;

    -- V17 sales lines: snapshots and price from the product; product active; OrderCode format
    INSERT INTO #Check SELECT 'V17', N'SalesOrderLines snapshots/price = product, product active; OrderCode = BM- + 32 lowercase hex', COUNT(*)
    FROM (
        SELECT l.SalesOrderLineId AS Id FROM dbo.SalesOrderLines l JOIN dbo.Products p ON p.ProductId = l.ProductId
        WHERE l.SKUSnapshot <> p.SKU OR l.ProductNameSnapshot <> p.Name OR l.UnitNameSnapshot <> p.UnitName
           OR l.UnitPrice <> p.SellingPrice OR p.IsActive = 0 OR l.Quantity <= 0
        UNION ALL
        SELECT so.SalesOrderId FROM dbo.SalesOrders so
        WHERE LEN(so.OrderCode) <> 35
           OR so.OrderCode COLLATE Latin1_General_BIN NOT LIKE N'BM-%'
           OR SUBSTRING(so.OrderCode, 4, 32) COLLATE Latin1_General_BIN LIKE N'%[^0-9a-f]%') v;

    -- V18 sales period and opening hours (store time)
    INSERT INTO #Check SELECT 'V18', N'Sales between 2026-11-02 and 2026-12-01, 07:00-21:00 store time', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE CONVERT(date, DATEADD(hour, 7, so.CreatedAt)) NOT BETWEEN '2026-11-02' AND '2026-12-01'
       OR DATEPART(hour, DATEADD(hour, 7, so.CreatedAt)) < 7
       OR DATEPART(hour, DATEADD(hour, 7, so.CreatedAt)) >= 21;

    -- V19 every action recorded as the MANAGER
    INSERT INTO #Check SELECT 'V19', N'All CreatedBy/ConfirmedBy = MANAGER user; EmployeeId/ConfirmedByEmployeeId = MANAGER employee', COUNT(*)
    FROM (
        SELECT 1 AS x FROM dbo.PurchaseOrders WHERE CreatedBy <> @ManagerUserId
        UNION ALL SELECT 1 FROM dbo.Receivings WHERE CreatedBy <> @ManagerUserId OR (ConfirmedBy IS NOT NULL AND ConfirmedBy <> @ManagerUserId)
        UNION ALL SELECT 1 FROM dbo.StockMovements WHERE CreatedBy <> @ManagerUserId
        UNION ALL SELECT 1 FROM dbo.SalesOrders WHERE EmployeeId <> @ManagerEmployeeId
        UNION ALL SELECT 1 FROM dbo.Payments WHERE ConfirmedByEmployeeId <> @ManagerEmployeeId) v;

    -- V20 only demo rows exist in the business tables
    INSERT INTO #Check SELECT 'V20', N'Every business-table row has a DE300000- demo GUID', COUNT(*)
    FROM (
        SELECT CategoryId AS Id FROM dbo.Categories
        UNION ALL SELECT SupplierId FROM dbo.Suppliers
        UNION ALL SELECT ProductId FROM dbo.Products
        UNION ALL SELECT PurchaseId FROM dbo.PurchaseOrders
        UNION ALL SELECT PurchaseLineId FROM dbo.PurchaseOrderDetails
        UNION ALL SELECT ReceivingId FROM dbo.Receivings
        UNION ALL SELECT LotId FROM dbo.InventoryLots
        UNION ALL SELECT ReceivingLineId FROM dbo.ReceivingDetails
        UNION ALL SELECT InventoryId FROM dbo.Inventory
        UNION ALL SELECT StockMovementId FROM dbo.StockMovements
        UNION ALL SELECT SalesOrderId FROM dbo.SalesOrders
        UNION ALL SELECT SalesOrderLineId FROM dbo.SalesOrderLines
        UNION ALL SELECT SalesOrderLineLotId FROM dbo.SalesOrderLineLots
        UNION ALL SELECT PaymentId FROM dbo.Payments) v
    WHERE CONVERT(char(36), v.Id) NOT LIKE 'DE300000-%';

    -- V21 expected master-data counts
    INSERT INTO #Check SELECT 'V21', N'Counts: 6 categories, 5 suppliers, 30 products, 10 POs, 44 PO lines, 8 receivings, 44 lots, 44 receiving lines, 42 inventory rows, 42 RECEIPT movements', 
           CASE WHEN (SELECT COUNT(*) FROM dbo.Categories) = 6 AND (SELECT COUNT(*) FROM dbo.Suppliers) = 5
                 AND (SELECT COUNT(*) FROM dbo.Products) = 30 AND (SELECT COUNT(*) FROM dbo.PurchaseOrders) = 10
                 AND (SELECT COUNT(*) FROM dbo.PurchaseOrderDetails) = 44 AND (SELECT COUNT(*) FROM dbo.Receivings) = 8
                 AND (SELECT COUNT(*) FROM dbo.InventoryLots) = 44 AND (SELECT COUNT(*) FROM dbo.ReceivingDetails) = 44
                 AND (SELECT COUNT(*) FROM dbo.Inventory) = 42
                 AND (SELECT COUNT(*) FROM dbo.StockMovements WHERE MovementType = N'RECEIPT') = 42
                THEN 0 ELSE 1 END;

    -- V22 sales volume is in the approved range (about 120 orders)
    INSERT INTO #Check SELECT 'V22', N'Between 100 and 125 sales orders, one payment each', 
           CASE WHEN (SELECT COUNT(*) FROM dbo.SalesOrders) BETWEEN 100 AND 125
                 AND (SELECT COUNT(*) FROM dbo.Payments) = (SELECT COUNT(*) FROM dbo.SalesOrders)
                THEN 0 ELSE 1 END;

    -- V23 protected tables identical to the start snapshot: every column, EXCEPT in both directions
    --     (binary collation + DATALENGTH; EXCEPT treats NULL = NULL), plus equal row counts.
    INSERT INTO #Check SELECT 'V23', N'Users, Employees, Roles, __EFMigrationsHistory identical to the start snapshot (EXCEPT both ways)',
          (SELECT COUNT(*) FROM (
               SELECT u.UserId, u.EmployeeId, u.Email COLLATE Latin1_General_100_BIN2 AS Email, DATALENGTH(u.Email) AS EmailBytes,
                      HASHBYTES('SHA2_256', u.PasswordHash) AS PasswordHashSha256, u.IsActive, u.RoleId FROM dbo.Users u
               EXCEPT
               SELECT s.UserId, s.EmployeeId, s.Email, s.EmailBytes, s.PasswordHashSha256, s.IsActive, s.RoleId FROM #SnapUsers s) d)
        + (SELECT COUNT(*) FROM (
               SELECT s.UserId, s.EmployeeId, s.Email, s.EmailBytes, s.PasswordHashSha256, s.IsActive, s.RoleId FROM #SnapUsers s
               EXCEPT
               SELECT u.UserId, u.EmployeeId, u.Email COLLATE Latin1_General_100_BIN2, DATALENGTH(u.Email),
                      HASHBYTES('SHA2_256', u.PasswordHash), u.IsActive, u.RoleId FROM dbo.Users u) d)
        + (SELECT COUNT(*) FROM (
               SELECT e.EmployeeId, e.FullName COLLATE Latin1_General_100_BIN2 AS FullName, DATALENGTH(e.FullName) AS FullNameBytes,
                      e.IsActive, e.PhoneNumber COLLATE Latin1_General_100_BIN2 AS PhoneNumber, DATALENGTH(e.PhoneNumber) AS PhoneNumberBytes
               FROM dbo.Employees e
               EXCEPT
               SELECT s.EmployeeId, s.FullName, s.FullNameBytes, s.IsActive, s.PhoneNumber, s.PhoneNumberBytes FROM #SnapEmployees s) d)
        + (SELECT COUNT(*) FROM (
               SELECT s.EmployeeId, s.FullName, s.FullNameBytes, s.IsActive, s.PhoneNumber, s.PhoneNumberBytes FROM #SnapEmployees s
               EXCEPT
               SELECT e.EmployeeId, e.FullName COLLATE Latin1_General_100_BIN2, DATALENGTH(e.FullName),
                      e.IsActive, e.PhoneNumber COLLATE Latin1_General_100_BIN2, DATALENGTH(e.PhoneNumber) FROM dbo.Employees e) d)
        + (SELECT COUNT(*) FROM (
               SELECT r.RoleId, r.RoleCode COLLATE Latin1_General_100_BIN2 AS RoleCode, DATALENGTH(r.RoleCode) AS RoleCodeBytes,
                      r.RoleName COLLATE Latin1_General_100_BIN2 AS RoleName, DATALENGTH(r.RoleName) AS RoleNameBytes,
                      r.Description COLLATE Latin1_General_100_BIN2 AS Description, DATALENGTH(r.Description) AS DescriptionBytes,
                      r.IsSystemRole, r.IsActive FROM dbo.Roles r
               EXCEPT
               SELECT s.RoleId, s.RoleCode, s.RoleCodeBytes, s.RoleName, s.RoleNameBytes, s.Description, s.DescriptionBytes,
                      s.IsSystemRole, s.IsActive FROM #SnapRoles s) d)
        + (SELECT COUNT(*) FROM (
               SELECT s.RoleId, s.RoleCode, s.RoleCodeBytes, s.RoleName, s.RoleNameBytes, s.Description, s.DescriptionBytes,
                      s.IsSystemRole, s.IsActive FROM #SnapRoles s
               EXCEPT
               SELECT r.RoleId, r.RoleCode COLLATE Latin1_General_100_BIN2, DATALENGTH(r.RoleCode),
                      r.RoleName COLLATE Latin1_General_100_BIN2, DATALENGTH(r.RoleName),
                      r.Description COLLATE Latin1_General_100_BIN2, DATALENGTH(r.Description),
                      r.IsSystemRole, r.IsActive FROM dbo.Roles r) d)
        + (SELECT COUNT(*) FROM (
               SELECT h.MigrationId COLLATE Latin1_General_100_BIN2 AS MigrationId, DATALENGTH(h.MigrationId) AS MigrationIdBytes,
                      h.ProductVersion COLLATE Latin1_General_100_BIN2 AS ProductVersion, DATALENGTH(h.ProductVersion) AS ProductVersionBytes
               FROM dbo.[__EFMigrationsHistory] h
               EXCEPT
               SELECT s.MigrationId, s.MigrationIdBytes, s.ProductVersion, s.ProductVersionBytes FROM #SnapMigrations s) d)
        + (SELECT COUNT(*) FROM (
               SELECT s.MigrationId, s.MigrationIdBytes, s.ProductVersion, s.ProductVersionBytes FROM #SnapMigrations s
               EXCEPT
               SELECT h.MigrationId COLLATE Latin1_General_100_BIN2, DATALENGTH(h.MigrationId),
                      h.ProductVersion COLLATE Latin1_General_100_BIN2, DATALENGTH(h.ProductVersion) FROM dbo.[__EFMigrationsHistory] h) d)
        + CASE WHEN (SELECT COUNT(*) FROM dbo.Users) = (SELECT COUNT(*) FROM #SnapUsers)
                AND (SELECT COUNT(*) FROM dbo.Employees) = (SELECT COUNT(*) FROM #SnapEmployees)
                AND (SELECT COUNT(*) FROM dbo.Roles) = (SELECT COUNT(*) FROM #SnapRoles)
                AND (SELECT COUNT(*) FROM dbo.[__EFMigrationsHistory]) = (SELECT COUNT(*) FROM #SnapMigrations)
               THEN 0 ELSE 1 END;

    -- V24 the recorded MANAGER is still an active MANAGER (User, Employee and system role all active)
    INSERT INTO #Check SELECT 'V24', N'The recorded MANAGER is still active: User, Employee, active system role with RoleCode exactly MANAGER (binary)',
           CASE WHEN EXISTS (SELECT 1 FROM dbo.Users u
                             JOIN dbo.Employees e ON e.EmployeeId = u.EmployeeId
                             JOIN dbo.Roles r ON r.RoleId = u.RoleId
                             WHERE u.UserId = @ManagerUserId AND e.EmployeeId = @ManagerEmployeeId
                               AND u.IsActive = 1 AND e.IsActive = 1
                               AND r.RoleCode COLLATE Latin1_General_100_BIN2 = N'MANAGER' COLLATE Latin1_General_100_BIN2 AND r.IsActive = 1 AND r.IsSystemRole = 1)
                THEN 0 ELSE 1 END;

    SELECT Code, Description, Violations, CASE WHEN Violations = 0 THEN N'PASS' ELSE N'FAIL' END AS Result
    FROM #Check ORDER BY Code;

    SELECT @Failures = STRING_AGG(CONVERT(nvarchar(10), Code) + N'=' + CONVERT(nvarchar(10), Violations), N', ')
    FROM #Check WHERE Violations <> 0;
    IF @Failures IS NOT NULL
    BEGIN
        SET @Failures = LEFT(N'Demo data checks failed (' + @Failures + N'). Everything was rolled back.', 2048);
        THROW 52100, @Failures, 1;
    END;

    /* 3.8 Summary, then COMMIT. (UNION ALL of SELECTs; no subqueries inside a VALUES constructor.) */
    SELECT t.TableName, t.RowsLoaded
    FROM (
        SELECT N'Categories' AS TableName, COUNT(*) AS RowsLoaded FROM dbo.Categories
        UNION ALL SELECT N'Suppliers', COUNT(*) FROM dbo.Suppliers
        UNION ALL SELECT N'Products', COUNT(*) FROM dbo.Products
        UNION ALL SELECT N'PurchaseOrders', COUNT(*) FROM dbo.PurchaseOrders
        UNION ALL SELECT N'PurchaseOrderDetails', COUNT(*) FROM dbo.PurchaseOrderDetails
        UNION ALL SELECT N'Receivings', COUNT(*) FROM dbo.Receivings
        UNION ALL SELECT N'InventoryLots', COUNT(*) FROM dbo.InventoryLots
        UNION ALL SELECT N'ReceivingDetails', COUNT(*) FROM dbo.ReceivingDetails
        UNION ALL SELECT N'Inventory', COUNT(*) FROM dbo.Inventory
        UNION ALL SELECT N'StockMovements', COUNT(*) FROM dbo.StockMovements
        UNION ALL SELECT N'SalesOrders', COUNT(*) FROM dbo.SalesOrders
        UNION ALL SELECT N'SalesOrderLines', COUNT(*) FROM dbo.SalesOrderLines
        UNION ALL SELECT N'SalesOrderLineLots', COUNT(*) FROM dbo.SalesOrderLineLots
        UNION ALL SELECT N'Payments', COUNT(*) FROM dbo.Payments) t
    ORDER BY t.TableName;

    COMMIT TRANSACTION;
    PRINT N'Demo data loaded and committed. Run 02_demo_data_verify.sql next.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT N'Demo data load FAILED and was rolled back. No business data was written.';
    THROW;
END CATCH;

DROP TABLE IF EXISTS #Cat, #Sup, #Prod, #PO, #POLine, #Rec, #Lot, #LotStock, #SO, #SOLine, #Alloc, #Picked,
                     #Check, #SnapUsers, #SnapEmployees, #SnapRoles, #SnapMigrations;
GO
