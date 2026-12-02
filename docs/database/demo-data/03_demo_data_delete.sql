/*
    BaoMart - DEMO DATA DELETE (Task 8.6.2)                                  *** DO NOT RUN WITHOUT APPROVAL ***

    Purpose
      Removes exactly the rows created by 01_demo_data_load.sql: every row whose primary key starts with
      DE300000- in the 14 business tables. Nothing else is deleted or changed.

    Refuses (nothing deleted) when real data depends on demo data, e.g.
      - a real product in a demo category, a real purchase order for a demo supplier,
      - a real sale / receiving / stock movement / inventory row that uses a demo product, lot,
        purchase order, receiving or sales order (for example after selling demo stock in POS, or after
        confirming the demo DRAFT receiving in the app).
      In that case the demo data can no longer be separated from real data; restore the backup taken
      before the load instead (see README.md), or keep the data.

    *** TEST-ONLY VERSION (Task 8.6.3) ***
      Runs ONLY in database BaoMart_DemoData_Test (exact name, checked before the transaction). There is no
      version for the real BaoMart database yet; do not edit the guard. A production version is created only
      after the test results are approved.

    Safety
      - Only in database BaoMart_DemoData_Test, only as login BaoMartApp.
      - SET XACT_ABORT ON, one SERIALIZABLE transaction, business tables locked (TABLOCKX) while it runs,
        TRY/CATCH with ROLLBACK.
      - Each DELETE must remove exactly the number of demo rows counted beforehand.
      - After deleting: no demo row may remain, the number of non-demo rows in every business table must be
        unchanged, and Users/Employees/Roles/__EFMigrationsHistory must be identical to a full snapshot taken at
        the start (every column, EXCEPT in both directions, binary collation; Users.PasswordHash compared as
        SHA2_256). These four tables are only read (HOLDLOCK), never written.
      - Edits made through the app to demo rows themselves (e.g. a changed demo product price) are deleted
        together with those rows.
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

-- TEST-ONLY: exact database name, binary comparison (no BaoMart, no similar names).
IF DB_NAME() IS NULL OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'BaoMart_DemoData_Test' COLLATE Latin1_General_100_BIN2
BEGIN
    THROW 53001, N'STOP: this test-only script runs only in database BaoMart_DemoData_Test. Nothing was deleted.', 1;
END;

IF ORIGINAL_LOGIN() <> N'BaoMartApp'
BEGIN
    THROW 53002, N'STOP: run this script as login BaoMartApp. Nothing was deleted.', 1;
END;

DROP TABLE IF EXISTS #Counts, #Refs, #SnapUsers, #SnapEmployees, #SnapRoles, #SnapMigrations;
CREATE TABLE #Counts (TableName sysname NOT NULL PRIMARY KEY, DemoRows int NOT NULL, OtherRows int NOT NULL);
CREATE TABLE #Refs (Code char(3) NOT NULL PRIMARY KEY, Description nvarchar(300) NOT NULL, Violations int NOT NULL);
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

DECLARE @Refused nvarchar(2048), @Expected int, @Deleted int, @Message nvarchar(2048);

BEGIN TRY
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
    BEGIN TRANSACTION;

    /* 1. Lock the business tables and count demo / other rows. */
    INSERT INTO #Counts (TableName, DemoRows, OtherRows)
    SELECT N'Categories', SUM(CASE WHEN CONVERT(char(36), CategoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), CategoryId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Categories WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'Suppliers', SUM(CASE WHEN CONVERT(char(36), SupplierId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), SupplierId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Suppliers WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'Products', SUM(CASE WHEN CONVERT(char(36), ProductId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), ProductId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Products WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'PurchaseOrders', SUM(CASE WHEN CONVERT(char(36), PurchaseId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), PurchaseId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.PurchaseOrders WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'PurchaseOrderDetails', SUM(CASE WHEN CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.PurchaseOrderDetails WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'Receivings', SUM(CASE WHEN CONVERT(char(36), ReceivingId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), ReceivingId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Receivings WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'InventoryLots', SUM(CASE WHEN CONVERT(char(36), LotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), LotId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.InventoryLots WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'ReceivingDetails', SUM(CASE WHEN CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.ReceivingDetails WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'Inventory', SUM(CASE WHEN CONVERT(char(36), InventoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), InventoryId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Inventory WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'StockMovements', SUM(CASE WHEN CONVERT(char(36), StockMovementId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), StockMovementId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.StockMovements WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'SalesOrders', SUM(CASE WHEN CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.SalesOrders WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'SalesOrderLines', SUM(CASE WHEN CONVERT(char(36), SalesOrderLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), SalesOrderLineId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.SalesOrderLines WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'SalesOrderLineLots', SUM(CASE WHEN CONVERT(char(36), SalesOrderLineLotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), SalesOrderLineLotId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.SalesOrderLineLots WITH (TABLOCKX, HOLDLOCK)
    UNION ALL SELECT N'Payments', SUM(CASE WHEN CONVERT(char(36), PaymentId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), SUM(CASE WHEN CONVERT(char(36), PaymentId) LIKE 'DE300000-%' THEN 0 ELSE 1 END) FROM dbo.Payments WITH (TABLOCKX, HOLDLOCK);
    UPDATE #Counts SET DemoRows = COALESCE(DemoRows, 0), OtherRows = COALESCE(OtherRows, 0);

    SELECT TableName, DemoRows, OtherRows FROM #Counts ORDER BY TableName;

    IF (SELECT SUM(DemoRows) FROM #Counts) = 0
    BEGIN
        THROW 53010, N'No demo rows (DE300000-) found. Nothing was deleted.', 1;
    END;

    -- Full snapshot of the protected tables (read with HOLDLOCK until COMMIT/ROLLBACK; never written).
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

    /* 2. Refuse when any NON-demo row references a demo row (every FK into a business table). */
    INSERT INTO #Refs SELECT 'R01', N'Real Products in a demo Category', COUNT(*)
    FROM dbo.Products x WHERE CONVERT(char(36), x.ProductId) NOT LIKE 'DE300000-%' AND CONVERT(char(36), x.CategoryId) LIKE 'DE300000-%';

    INSERT INTO #Refs SELECT 'R02', N'Real PurchaseOrders for a demo Supplier', COUNT(*)
    FROM dbo.PurchaseOrders x WHERE CONVERT(char(36), x.PurchaseId) NOT LIKE 'DE300000-%' AND CONVERT(char(36), x.SupplierId) LIKE 'DE300000-%';

    INSERT INTO #Refs SELECT 'R03', N'Real InventoryLots of a demo Product or demo Supplier', COUNT(*)
    FROM dbo.InventoryLots x WHERE CONVERT(char(36), x.LotId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.ProductId) LIKE 'DE300000-%' OR CONVERT(char(36), x.SupplierId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R04', N'Real PurchaseOrderDetails on a demo PurchaseOrder or demo Product', COUNT(*)
    FROM dbo.PurchaseOrderDetails x WHERE CONVERT(char(36), x.PurchaseLineId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.PurchaseId) LIKE 'DE300000-%' OR CONVERT(char(36), x.ProductId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R05', N'Real Receivings of a demo PurchaseOrder', COUNT(*)
    FROM dbo.Receivings x WHERE CONVERT(char(36), x.ReceivingId) NOT LIKE 'DE300000-%' AND CONVERT(char(36), x.PurchaseId) LIKE 'DE300000-%';

    INSERT INTO #Refs SELECT 'R06', N'Real ReceivingDetails on a demo Receiving, PurchaseOrder line or Lot', COUNT(*)
    FROM dbo.ReceivingDetails x WHERE CONVERT(char(36), x.ReceivingLineId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.ReceivingId) LIKE 'DE300000-%' OR CONVERT(char(36), x.PurchaseLineId) LIKE 'DE300000-%'
           OR CONVERT(char(36), x.LotId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R07', N'Real Inventory rows of a demo Product or Lot', COUNT(*)
    FROM dbo.Inventory x WHERE CONVERT(char(36), x.InventoryId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.ProductId) LIKE 'DE300000-%' OR CONVERT(char(36), x.LotId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R08', N'Real StockMovements of a demo Product, Lot, Receiving or SalesOrder', COUNT(*)
    FROM dbo.StockMovements x WHERE CONVERT(char(36), x.StockMovementId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.ProductId) LIKE 'DE300000-%' OR CONVERT(char(36), x.LotId) LIKE 'DE300000-%'
           OR CONVERT(char(36), x.ReceivingId) LIKE 'DE300000-%' OR CONVERT(char(36), x.SalesOrderId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R09', N'Real SalesOrderLines on a demo SalesOrder or of a demo Product (demo product sold in POS)', COUNT(*)
    FROM dbo.SalesOrderLines x WHERE CONVERT(char(36), x.SalesOrderLineId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.SalesOrderId) LIKE 'DE300000-%' OR CONVERT(char(36), x.ProductId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R10', N'Real SalesOrderLineLots on a demo SalesOrderLine or demo Lot', COUNT(*)
    FROM dbo.SalesOrderLineLots x WHERE CONVERT(char(36), x.SalesOrderLineLotId) NOT LIKE 'DE300000-%'
      AND (CONVERT(char(36), x.SalesOrderLineId) LIKE 'DE300000-%' OR CONVERT(char(36), x.LotId) LIKE 'DE300000-%');

    INSERT INTO #Refs SELECT 'R11', N'Real Payments of a demo SalesOrder', COUNT(*)
    FROM dbo.Payments x WHERE CONVERT(char(36), x.PaymentId) NOT LIKE 'DE300000-%' AND CONVERT(char(36), x.SalesOrderId) LIKE 'DE300000-%';

    SELECT Code, Description, Violations, CASE WHEN Violations = 0 THEN N'OK' ELSE N'BLOCKS DELETE' END AS Result
    FROM #Refs ORDER BY Code;

    SELECT @Refused = STRING_AGG(CONVERT(nvarchar(10), Code) + N'=' + CONVERT(nvarchar(10), Violations), N', ')
    FROM #Refs WHERE Violations <> 0;
    IF @Refused IS NOT NULL
    BEGIN
        SET @Message = LEFT(N'REFUSED: real data references demo data (' + @Refused
            + N'). Nothing was deleted. Demo data can no longer be separated; restore the pre-load backup or keep the data.', 2048);
        THROW 53020, @Message, 1;
    END;

    /* 3. Delete in reverse FK order; every DELETE must remove exactly the counted demo rows. */
    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Payments';
    DELETE FROM dbo.Payments WHERE CONVERT(char(36), PaymentId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Payments: deleted ', @Deleted, N', expected ', @Expected); THROW 53030, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'StockMovements';
    DELETE FROM dbo.StockMovements WHERE CONVERT(char(36), StockMovementId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'StockMovements: deleted ', @Deleted, N', expected ', @Expected); THROW 53031, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'SalesOrderLineLots';
    DELETE FROM dbo.SalesOrderLineLots WHERE CONVERT(char(36), SalesOrderLineLotId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'SalesOrderLineLots: deleted ', @Deleted, N', expected ', @Expected); THROW 53032, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'SalesOrderLines';
    DELETE FROM dbo.SalesOrderLines WHERE CONVERT(char(36), SalesOrderLineId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'SalesOrderLines: deleted ', @Deleted, N', expected ', @Expected); THROW 53033, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'SalesOrders';
    DELETE FROM dbo.SalesOrders WHERE CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'SalesOrders: deleted ', @Deleted, N', expected ', @Expected); THROW 53034, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Inventory';
    DELETE FROM dbo.Inventory WHERE CONVERT(char(36), InventoryId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Inventory: deleted ', @Deleted, N', expected ', @Expected); THROW 53035, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'ReceivingDetails';
    DELETE FROM dbo.ReceivingDetails WHERE CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'ReceivingDetails: deleted ', @Deleted, N', expected ', @Expected); THROW 53036, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Receivings';
    DELETE FROM dbo.Receivings WHERE CONVERT(char(36), ReceivingId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Receivings: deleted ', @Deleted, N', expected ', @Expected); THROW 53037, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'InventoryLots';
    DELETE FROM dbo.InventoryLots WHERE CONVERT(char(36), LotId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'InventoryLots: deleted ', @Deleted, N', expected ', @Expected); THROW 53038, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'PurchaseOrderDetails';
    DELETE FROM dbo.PurchaseOrderDetails WHERE CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'PurchaseOrderDetails: deleted ', @Deleted, N', expected ', @Expected); THROW 53039, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'PurchaseOrders';
    DELETE FROM dbo.PurchaseOrders WHERE CONVERT(char(36), PurchaseId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'PurchaseOrders: deleted ', @Deleted, N', expected ', @Expected); THROW 53040, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Products';
    DELETE FROM dbo.Products WHERE CONVERT(char(36), ProductId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Products: deleted ', @Deleted, N', expected ', @Expected); THROW 53041, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Suppliers';
    DELETE FROM dbo.Suppliers WHERE CONVERT(char(36), SupplierId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Suppliers: deleted ', @Deleted, N', expected ', @Expected); THROW 53042, @Message, 1; END;

    SELECT @Expected = DemoRows FROM #Counts WHERE TableName = N'Categories';
    DELETE FROM dbo.Categories WHERE CONVERT(char(36), CategoryId) LIKE 'DE300000-%';
    SET @Deleted = @@ROWCOUNT;
    IF @Deleted <> @Expected BEGIN SET @Message = CONCAT(N'Categories: deleted ', @Deleted, N', expected ', @Expected); THROW 53043, @Message, 1; END;

    /* 4. Post-checks: no demo rows left, other rows untouched, protected tables unchanged. */
    -- (UNION ALL of SELECTs; no subqueries inside a VALUES constructor.)
    IF EXISTS (
        SELECT 1
        FROM (
            SELECT N'Categories' AS TableName, COUNT(*) AS RowsLeft, SUM(CASE WHEN CONVERT(char(36), CategoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) AS DemoLeft FROM dbo.Categories
            UNION ALL SELECT N'Suppliers', COUNT(*), SUM(CASE WHEN CONVERT(char(36), SupplierId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.Suppliers
            UNION ALL SELECT N'Products', COUNT(*), SUM(CASE WHEN CONVERT(char(36), ProductId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.Products
            UNION ALL SELECT N'PurchaseOrders', COUNT(*), SUM(CASE WHEN CONVERT(char(36), PurchaseId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.PurchaseOrders
            UNION ALL SELECT N'PurchaseOrderDetails', COUNT(*), SUM(CASE WHEN CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.PurchaseOrderDetails
            UNION ALL SELECT N'Receivings', COUNT(*), SUM(CASE WHEN CONVERT(char(36), ReceivingId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.Receivings
            UNION ALL SELECT N'InventoryLots', COUNT(*), SUM(CASE WHEN CONVERT(char(36), LotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.InventoryLots
            UNION ALL SELECT N'ReceivingDetails', COUNT(*), SUM(CASE WHEN CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.ReceivingDetails
            UNION ALL SELECT N'Inventory', COUNT(*), SUM(CASE WHEN CONVERT(char(36), InventoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.Inventory
            UNION ALL SELECT N'StockMovements', COUNT(*), SUM(CASE WHEN CONVERT(char(36), StockMovementId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.StockMovements
            UNION ALL SELECT N'SalesOrders', COUNT(*), SUM(CASE WHEN CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.SalesOrders
            UNION ALL SELECT N'SalesOrderLines', COUNT(*), SUM(CASE WHEN CONVERT(char(36), SalesOrderLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.SalesOrderLines
            UNION ALL SELECT N'SalesOrderLineLots', COUNT(*), SUM(CASE WHEN CONVERT(char(36), SalesOrderLineLotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.SalesOrderLineLots
            UNION ALL SELECT N'Payments', COUNT(*), SUM(CASE WHEN CONVERT(char(36), PaymentId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) FROM dbo.Payments) now
        JOIN #Counts c ON c.TableName = now.TableName
        WHERE now.RowsLeft <> c.OtherRows OR COALESCE(now.DemoLeft, 0) <> 0)
    BEGIN
        THROW 53050, N'Post-check failed: remaining rows differ from the non-demo rows counted before. Rolled back.', 1;
    END;

    -- Protected tables identical to the start snapshot (same comparison as V23 in 01_demo_data_load.sql).
    IF (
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
               THEN 0 ELSE 1 END
       ) <> 0
    BEGIN
        THROW 53051, N'Post-check failed: Users/Employees/Roles/__EFMigrationsHistory changed. Rolled back.', 1;
    END;

    COMMIT TRANSACTION;
    SELECT TableName, DemoRows AS DeletedRows, OtherRows AS RowsKept FROM #Counts ORDER BY TableName;
    PRINT N'Demo data deleted and committed. Business tables now contain only the non-demo rows counted above.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT N'Demo data delete FAILED or was REFUSED and was rolled back. Nothing was deleted.';
    THROW;
END CATCH;

DROP TABLE IF EXISTS #Counts, #Refs, #SnapUsers, #SnapEmployees, #SnapRoles, #SnapMigrations;
GO
