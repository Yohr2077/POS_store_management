/*
    BaoMart - DEMO DATA VERIFY (Task 8.6.2, revised Task 8.6.3)                READ-ONLY, TEST-ONLY

    *** TEST-ONLY VERSION ***
      Runs ONLY in database BaoMart_DemoData_Test (exact name). There is no version for the real BaoMart
      database yet; do not edit the guard. A production version is created only after approval.

    Purpose
      Re-runs the business checks of 01_demo_data_load.sql (V01..V18 are copied verbatim from it) against the
      data that is in the database now, checks the protected tables and the recorded MANAGER (V23, V24),
      compares with the 2026-12-02 backup baseline (INFO only), prints SHA2_256 fingerprints of the protected
      tables (R0) and demo reports R1..R7.

    Business rules (PASS/FAIL) vs baseline facts (INFO)
      V01..V19, V21..V24 are business rules that must always hold for the demo data.
      V20 and the BASELINE result set are INFO: they describe the 2026-12-02 backup and are expected to change
      once real data or accounts are added.

    Read-only: no INSERT/UPDATE/DELETE/MERGE on any database table, no transaction, no DDL, no dynamic SQL.
    The only writes go to the batch-local table variable @Check.

    Run (test database only):
      sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -b -f 65001 -i 02_demo_data_verify.sql
*/
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
GO

SET NOCOUNT ON;

-- TEST-ONLY: exact database name, binary comparison (no BaoMart, no similar names).
IF DB_NAME() IS NULL OR DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'BaoMart_DemoData_Test' COLLATE Latin1_General_100_BIN2
BEGIN
    THROW 52201, N'STOP: this test-only verification runs only in database BaoMart_DemoData_Test.', 1;
END;

DECLARE @Check TABLE (Code char(3) NOT NULL PRIMARY KEY, Description nvarchar(200) NOT NULL, Violations int NOT NULL);
DECLARE @ManagerUserId uniqueidentifier, @ManagerEmployeeId uniqueidentifier;

-- The MANAGER recorded by the load script (creator of demo purchase order 1).
SELECT @ManagerUserId = po.CreatedBy, @ManagerEmployeeId = u.EmployeeId
FROM dbo.PurchaseOrders po
JOIN dbo.Users u ON u.UserId = po.CreatedBy
WHERE po.PurchaseId = CONVERT(uniqueidentifier, 'DE300000-0004-4000-8000-000000000001');

IF @ManagerUserId IS NULL
BEGIN
    THROW 52202, N'No demo data found (demo purchase order DE300000-0004-4000-8000-000000000001 is missing).', 1;
END;

    -- V01 sales line totals
    INSERT INTO @Check SELECT 'V01', N'SalesOrderLines.LineTotal = ROUND(Quantity * UnitPrice, 2)', COUNT(*)
    FROM dbo.SalesOrderLines WHERE LineTotal <> ROUND(Quantity * UnitPrice, 2);

    -- V02 order totals and status
    INSERT INTO @Check SELECT 'V02', N'SalesOrders: Subtotal = sum of lines, TotalAmount = Subtotal, COMPLETED, has lines', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE so.Status <> N'COMPLETED' OR so.TotalAmount <> so.Subtotal
       OR so.Subtotal <> COALESCE((SELECT SUM(l.LineTotal) FROM dbo.SalesOrderLines l WHERE l.SalesOrderId = so.SalesOrderId), -1);

    -- V03 exactly one payment per order
    INSERT INTO @Check SELECT 'V03', N'Each SalesOrder has exactly one Payment', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE (SELECT COUNT(*) FROM dbo.Payments p WHERE p.SalesOrderId = so.SalesOrderId) <> 1;

    -- V04 payment amount, method, time and confirmer
    INSERT INTO @Check SELECT 'V04', N'Payment.Amount = TotalAmount, CASH/QR, PaidAt = CreatedAt, confirmer = seller', COUNT(*)
    FROM dbo.Payments p JOIN dbo.SalesOrders so ON so.SalesOrderId = p.SalesOrderId
    WHERE p.Amount <> so.TotalAmount OR p.PaymentMethod NOT IN (N'CASH', N'QR')
       OR p.PaidAt <> so.CreatedAt OR p.ConfirmedByEmployeeId <> so.EmployeeId;

    -- V05 lot allocation covers each line exactly, same product
    INSERT INTO @Check SELECT 'V05', N'SalesOrderLineLots sum = line quantity and lots belong to the line product', COUNT(*)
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
    INSERT INTO @Check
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
    INSERT INTO @Check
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
    INSERT INTO @Check SELECT 'V08', N'Running stock per lot is never negative', COUNT(*)
    FROM (
        SELECT SUM(CASE m.MovementType WHEN N'RECEIPT' THEN m.QuantityChange ELSE -m.QuantityChange END)
                   OVER (PARTITION BY m.LotId ORDER BY m.CreatedAt, CASE m.MovementType WHEN N'RECEIPT' THEN 0 ELSE 1 END, m.StockMovementId
                         ROWS UNBOUNDED PRECEDING) AS Running
        FROM dbo.StockMovements m) b
    WHERE b.Running < 0;

    -- V09 Inventory = receipts - sales, one row per received lot, no legacy rows
    INSERT INTO @Check SELECT 'V09', N'Inventory.QuantityOnHand = RECEIPT - SALE per lot; one row per received lot; no LotId NULL rows', COUNT(*)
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
    INSERT INTO @Check SELECT 'V10', N'Per product: SUM(Inventory) = SUM(RECEIPT) - SUM(SALE)', COUNT(*)
    FROM dbo.Products p
    WHERE COALESCE((SELECT SUM(i.QuantityOnHand) FROM dbo.Inventory i WHERE i.ProductId = p.ProductId), 0)
       <> COALESCE((SELECT SUM(CASE m.MovementType WHEN N'RECEIPT' THEN m.QuantityChange ELSE -m.QuantityChange END)
                    FROM dbo.StockMovements m WHERE m.ProductId = p.ProductId), 0);

    -- V11 no sale from an expired lot, or from a lot without expiry in a category that requires one
    INSERT INTO @Check SELECT 'V11', N'No SALE from a lot that was not sellable on the store date of the sale', COUNT(*)
    FROM dbo.StockMovements m
    JOIN dbo.InventoryLots lot ON lot.LotId = m.LotId
    JOIN dbo.Products p ON p.ProductId = lot.ProductId
    JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
    WHERE m.MovementType = N'SALE'
      AND ((lot.ExpiryDate IS NOT NULL AND lot.ExpiryDate < CONVERT(date, DATEADD(hour, 7, m.CreatedAt)))
           OR (lot.ExpiryDate IS NULL AND c.RequiresExpiryDate = 1));

    -- V12 a lot is sold only after its receiving was confirmed
    INSERT INTO @Check SELECT 'V12', N'No SALE before (or without) the confirmed receipt of its lot', COUNT(*)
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
    INSERT INTO @Check
    SELECT 'V13', N'FEFO: lots earlier in FEFO order than the last lot used were fully consumed', COUNT(*)
    FROM Ranked rk JOIN LastUsed u ON u.SalesOrderLineId = rk.SalesOrderLineId
    WHERE rk.Rk < u.MaxRk AND rk.Taken <> rk.StockBefore;

    -- V14 FEFO is unambiguous: no two lots of a product share (ExpiryDate, CreatedAt)
    INSERT INTO @Check SELECT 'V14', N'No FEFO ties between lots of the same product', COUNT(*)
    FROM (SELECT lot.ProductId FROM dbo.InventoryLots lot
          GROUP BY lot.ProductId, lot.ExpiryDate, lot.CreatedAt HAVING COUNT(*) > 1) v;

    -- V15 purchase orders: totals, snapshots, status vs receivings
    INSERT INTO @Check SELECT 'V15', N'PurchaseOrders/Details: totals, snapshots and status consistent with receivings', COUNT(*)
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
    INSERT INTO @Check SELECT 'V16', N'Receivings/Details/Lots: quantities, PO/lot links, confirm fields, expiry policy', COUNT(*)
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
    INSERT INTO @Check SELECT 'V17', N'SalesOrderLines snapshots/price = product, product active; OrderCode = BM- + 32 lowercase hex', COUNT(*)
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
    INSERT INTO @Check SELECT 'V18', N'Sales between 2026-11-02 and 2026-12-01, 07:00-21:00 store time', COUNT(*)
    FROM dbo.SalesOrders so
    WHERE CONVERT(date, DATEADD(hour, 7, so.CreatedAt)) NOT BETWEEN '2026-11-02' AND '2026-12-01'
       OR DATEPART(hour, DATEADD(hour, 7, so.CreatedAt)) < 7
       OR DATEPART(hour, DATEADD(hour, 7, so.CreatedAt)) >= 21;

    -- V19 every demo action recorded as the MANAGER
    INSERT INTO @Check SELECT 'V19', N'Demo rows: CreatedBy/ConfirmedBy = MANAGER user; EmployeeId/ConfirmedByEmployeeId = MANAGER employee', COUNT(*)
    FROM (
        SELECT 1 AS x FROM dbo.PurchaseOrders WHERE CONVERT(char(36), PurchaseId) LIKE 'DE300000-%' AND CreatedBy <> @ManagerUserId
        UNION ALL SELECT 1 FROM dbo.Receivings WHERE CONVERT(char(36), ReceivingId) LIKE 'DE300000-%'
              AND (CreatedBy <> @ManagerUserId OR (ConfirmedBy IS NOT NULL AND ConfirmedBy <> @ManagerUserId))
        UNION ALL SELECT 1 FROM dbo.StockMovements WHERE CONVERT(char(36), StockMovementId) LIKE 'DE300000-%' AND CreatedBy <> @ManagerUserId
        UNION ALL SELECT 1 FROM dbo.SalesOrders WHERE CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%' AND EmployeeId <> @ManagerEmployeeId
        UNION ALL SELECT 1 FROM dbo.Payments WHERE CONVERT(char(36), PaymentId) LIKE 'DE300000-%' AND ConfirmedByEmployeeId <> @ManagerEmployeeId) v;

    -- V20 INFO: rows that are NOT demo data (0 right after the load; real data added later shows here)
    INSERT INTO @Check SELECT 'V20', N'INFO: non-demo rows in business tables (0 right after the load)', COUNT(*)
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

    -- V21 demo master-data counts
    INSERT INTO @Check SELECT 'V21', N'Demo counts: 6 categories, 5 suppliers, 30 products, 10 POs, 44 PO lines, 8 receivings, 44 lots, 44 receiving lines, 42 inventory rows, 42 RECEIPT movements',
           CASE WHEN (SELECT COUNT(*) FROM dbo.Categories WHERE CONVERT(char(36), CategoryId) LIKE 'DE300000-%') = 6
                 AND (SELECT COUNT(*) FROM dbo.Suppliers WHERE CONVERT(char(36), SupplierId) LIKE 'DE300000-%') = 5
                 AND (SELECT COUNT(*) FROM dbo.Products WHERE CONVERT(char(36), ProductId) LIKE 'DE300000-%') = 30
                 AND (SELECT COUNT(*) FROM dbo.PurchaseOrders WHERE CONVERT(char(36), PurchaseId) LIKE 'DE300000-%') = 10
                 AND (SELECT COUNT(*) FROM dbo.PurchaseOrderDetails WHERE CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%') = 44
                 AND (SELECT COUNT(*) FROM dbo.Receivings WHERE CONVERT(char(36), ReceivingId) LIKE 'DE300000-%') = 8
                 AND (SELECT COUNT(*) FROM dbo.InventoryLots WHERE CONVERT(char(36), LotId) LIKE 'DE300000-%') = 44
                 AND (SELECT COUNT(*) FROM dbo.ReceivingDetails WHERE CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%') = 44
                 AND (SELECT COUNT(*) FROM dbo.Inventory WHERE CONVERT(char(36), InventoryId) LIKE 'DE300000-%') = 42
                 AND (SELECT COUNT(*) FROM dbo.StockMovements WHERE MovementType = N'RECEIPT' AND CONVERT(char(36), StockMovementId) LIKE 'DE300000-%') = 42
                THEN 0 ELSE 1 END;

    -- V22 demo sales volume
    INSERT INTO @Check SELECT 'V22', N'Between 100 and 125 demo sales orders, one demo payment each',
           CASE WHEN (SELECT COUNT(*) FROM dbo.SalesOrders WHERE CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%') BETWEEN 100 AND 125
                 AND (SELECT COUNT(*) FROM dbo.Payments WHERE CONVERT(char(36), PaymentId) LIKE 'DE300000-%')
                   = (SELECT COUNT(*) FROM dbo.SalesOrders WHERE CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%')
                THEN 0 ELSE 1 END;

    -- V23 business rule for the protected tables (not tied to the backup): no demo GUID was ever written to
    --     Users/Employees/Roles, and EACH of the four required system roles is checked on its own: it must
    --     exist with exactly that RoleCode (binary comparison), IsSystemRole = 1 and IsActive = 1.
    --     A missing or invalid role adds 1; the VALUES list holds only literals (no subqueries).
    INSERT INTO @Check SELECT 'V23', N'Users/Employees/Roles contain no DE300000- demo GUID; each of ADMIN, MANAGER, CASHIER, WAREHOUSE_STAFF exists as an active system role (binary RoleCode)',
          (SELECT COUNT(*) FROM dbo.Users u
           WHERE CONVERT(char(36), u.UserId) LIKE 'DE300000-%' OR CONVERT(char(36), u.EmployeeId) LIKE 'DE300000-%'
              OR CONVERT(char(36), u.RoleId) LIKE 'DE300000-%')
        + (SELECT COUNT(*) FROM dbo.Employees e WHERE CONVERT(char(36), e.EmployeeId) LIKE 'DE300000-%')
        + (SELECT COUNT(*) FROM dbo.Roles r WHERE CONVERT(char(36), r.RoleId) LIKE 'DE300000-%')
        + (SELECT COUNT(*)
           FROM (VALUES (N'ADMIN'), (N'MANAGER'), (N'CASHIER'), (N'WAREHOUSE_STAFF')) req (RoleCode)
           WHERE NOT EXISTS (
               SELECT 1 FROM dbo.Roles r
               WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = req.RoleCode COLLATE Latin1_General_100_BIN2
                 AND r.IsSystemRole = 1
                 AND r.IsActive = 1));

    -- V24 recorded MANAGER still an active MANAGER (User, Employee and system role all active)
    INSERT INTO @Check SELECT 'V24', N'The recorded MANAGER is still active: User, Employee, active system role with RoleCode exactly MANAGER (binary)',
           CASE WHEN EXISTS (SELECT 1 FROM dbo.Users u
                             JOIN dbo.Employees e ON e.EmployeeId = u.EmployeeId
                             JOIN dbo.Roles r ON r.RoleId = u.RoleId
                             WHERE u.UserId = @ManagerUserId AND u.IsActive = 1 AND e.IsActive = 1
                               AND r.RoleCode COLLATE Latin1_General_100_BIN2 = N'MANAGER' COLLATE Latin1_General_100_BIN2 AND r.IsActive = 1 AND r.IsSystemRole = 1)
                THEN 0 ELSE 1 END;

SELECT Code, Description, Violations,
       CASE WHEN Code = 'V20' THEN N'INFO' WHEN Violations = 0 THEN N'PASS' ELSE N'FAIL' END AS Result
FROM @Check ORDER BY Code;

-- V23 detail: one row per required system role (explains a V23 FAIL; same conditions as V23).
SELECT req.RoleCode AS RequiredRole,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.Roles r
                         WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = req.RoleCode COLLATE Latin1_General_100_BIN2)
            THEN N'yes' ELSE N'NO' END AS ExistsExactCode,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.Roles r
                         WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = req.RoleCode COLLATE Latin1_General_100_BIN2
                           AND r.IsSystemRole = 1 AND r.IsActive = 1)
            THEN N'PASS' ELSE N'FAIL' END AS Result
FROM (VALUES (N'ADMIN'), (N'MANAGER'), (N'CASHIER'), (N'WAREHOUSE_STAFF')) req (RoleCode)
ORDER BY req.RoleCode;

/* ---------------- Baseline (INFO only, valid for the 2026-12-02 backup, NOT a business rule) ----------------
   Facts audited read-only on 2026-12-02 (Task 8.6.1). They are expected to differ after accounts are created
   or migrations are applied; a difference here is a reason to investigate, not an automatic failure. */
SELECT N'BASELINE-ONLY' AS Kind, b.Item, b.Expected, b.Actual,
       CASE WHEN b.Expected = b.Actual THEN N'MATCH' ELSE N'DIFFERS' END AS Result
FROM (
    SELECT N'Users rows' AS Item, CONVERT(bigint, 3) AS Expected, COUNT_BIG(*) AS Actual FROM dbo.Users
    UNION ALL SELECT N'Employees rows', 4, COUNT_BIG(*) FROM dbo.Employees
    UNION ALL SELECT N'Roles rows', 4, COUNT_BIG(*) FROM dbo.Roles
    UNION ALL SELECT N'__EFMigrationsHistory rows', 11, COUNT_BIG(*) FROM dbo.[__EFMigrationsHistory]
    UNION ALL SELECT N'Active ADMIN users', 2, COUNT_BIG(*) FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId = u.RoleId
              WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = N'ADMIN' COLLATE Latin1_General_100_BIN2 AND u.IsActive = 1
    UNION ALL SELECT N'Active MANAGER users', 1, COUNT_BIG(*) FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId = u.RoleId
              WHERE r.RoleCode COLLATE Latin1_General_100_BIN2 = N'MANAGER' COLLATE Latin1_General_100_BIN2 AND u.IsActive = 1
    UNION ALL SELECT N'Employees without a User', 1, COUNT_BIG(*) FROM dbo.Employees e
              WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.EmployeeId = e.EmployeeId)) b
ORDER BY b.Item;

/* ---------------- R0 fingerprints of the protected tables (INFO) ----------------
   Same expression as the BASELINE result set printed by 01_demo_data_load.sql. Equal values for a table mean
   its rows very likely did not change since the load started; SHA2_256 over this serialization is strong
   evidence, not absolute proof. */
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

SELECT N'CURRENT' AS Snapshot, f.TableName, f.RowCnt, f.Sha256
FROM (
    SELECT N'Users' AS TableName, @FpUsersRows AS RowCnt, @FpUsersSha256 AS Sha256
    UNION ALL SELECT N'Employees', @FpEmployeesRows, @FpEmployeesSha256
    UNION ALL SELECT N'Roles', @FpRolesRows, @FpRolesSha256
    UNION ALL SELECT N'__EFMigrationsHistory', @FpMigrationsRows, @FpMigrationsSha256) f
ORDER BY f.TableName;

/* ---------------- Reports ---------------- */

-- R1 rows per table: demo vs other (UNION ALL of SELECTs; no subqueries inside a VALUES constructor)
SELECT t.TableName, COALESCE(t.DemoRows, 0) AS DemoRows, t.TotalRows - COALESCE(t.DemoRows, 0) AS OtherRows
FROM (
    SELECT N'Categories' AS TableName, SUM(CASE WHEN CONVERT(char(36), CategoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END) AS DemoRows, COUNT(*) AS TotalRows FROM dbo.Categories
    UNION ALL SELECT N'Suppliers', SUM(CASE WHEN CONVERT(char(36), SupplierId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.Suppliers
    UNION ALL SELECT N'Products', SUM(CASE WHEN CONVERT(char(36), ProductId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.Products
    UNION ALL SELECT N'PurchaseOrders', SUM(CASE WHEN CONVERT(char(36), PurchaseId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.PurchaseOrders
    UNION ALL SELECT N'PurchaseOrderDetails', SUM(CASE WHEN CONVERT(char(36), PurchaseLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.PurchaseOrderDetails
    UNION ALL SELECT N'Receivings', SUM(CASE WHEN CONVERT(char(36), ReceivingId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.Receivings
    UNION ALL SELECT N'InventoryLots', SUM(CASE WHEN CONVERT(char(36), LotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.InventoryLots
    UNION ALL SELECT N'ReceivingDetails', SUM(CASE WHEN CONVERT(char(36), ReceivingLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.ReceivingDetails
    UNION ALL SELECT N'Inventory', SUM(CASE WHEN CONVERT(char(36), InventoryId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.Inventory
    UNION ALL SELECT N'StockMovements', SUM(CASE WHEN CONVERT(char(36), StockMovementId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.StockMovements
    UNION ALL SELECT N'SalesOrders', SUM(CASE WHEN CONVERT(char(36), SalesOrderId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.SalesOrders
    UNION ALL SELECT N'SalesOrderLines', SUM(CASE WHEN CONVERT(char(36), SalesOrderLineId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.SalesOrderLines
    UNION ALL SELECT N'SalesOrderLineLots', SUM(CASE WHEN CONVERT(char(36), SalesOrderLineLotId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.SalesOrderLineLots
    UNION ALL SELECT N'Payments', SUM(CASE WHEN CONVERT(char(36), PaymentId) LIKE 'DE300000-%' THEN 1 ELSE 0 END), COUNT(*) FROM dbo.Payments) t
ORDER BY t.TableName;

-- R2 revenue per store day
SELECT CONVERT(date, DATEADD(hour, 7, so.CreatedAt)) AS StoreDate,
       COUNT(*) AS Orders, SUM(so.TotalAmount) AS Revenue,
       SUM(CASE WHEN p.PaymentMethod = N'CASH' THEN p.Amount ELSE 0 END) AS Cash,
       SUM(CASE WHEN p.PaymentMethod = N'QR' THEN p.Amount ELSE 0 END) AS QR
FROM dbo.SalesOrders so JOIN dbo.Payments p ON p.SalesOrderId = so.SalesOrderId
GROUP BY CONVERT(date, DATEADD(hour, 7, so.CreatedAt))
ORDER BY StoreDate;

-- R3 totals by payment method
SELECT p.PaymentMethod, COUNT(*) AS Orders, SUM(p.Amount) AS Amount
FROM dbo.Payments p GROUP BY p.PaymentMethod ORDER BY p.PaymentMethod;

-- R4 top 10 products by revenue
SELECT TOP (10) l.SKUSnapshot AS SKU, l.ProductNameSnapshot AS Product, SUM(l.Quantity) AS Quantity, SUM(l.LineTotal) AS Revenue
FROM dbo.SalesOrderLines l
GROUP BY l.SKUSnapshot, l.ProductNameSnapshot
ORDER BY Revenue DESC, SKU;

-- R5 stock per product today (store date): on hand, sellable now, expired or not sellable
DECLARE @Today date = CONVERT(date, DATEADD(hour, 7, SYSUTCDATETIME()));
SELECT p.SKU, p.Name, p.IsActive,
       COALESCE(SUM(i.QuantityOnHand), 0) AS OnHand,
       COALESCE(SUM(CASE WHEN lot.ExpiryDate >= @Today OR (lot.ExpiryDate IS NULL AND c.RequiresExpiryDate = 0) THEN i.QuantityOnHand END), 0) AS SellableToday,
       COALESCE(SUM(CASE WHEN NOT (lot.ExpiryDate >= @Today OR (lot.ExpiryDate IS NULL AND c.RequiresExpiryDate = 0)) THEN i.QuantityOnHand END), 0) AS NotSellable
FROM dbo.Products p
JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
LEFT JOIN dbo.Inventory i ON i.ProductId = p.ProductId
LEFT JOIN dbo.InventoryLots lot ON lot.LotId = i.LotId
GROUP BY p.SKU, p.Name, p.IsActive
ORDER BY p.SKU;

-- R6 lots with stock that expire within 14 days (or already expired)
SELECT p.SKU, p.Name, lot.LotCode, lot.ExpiryDate, i.QuantityOnHand,
       DATEDIFF(day, @Today, lot.ExpiryDate) AS DaysLeft
FROM dbo.Inventory i
JOIN dbo.InventoryLots lot ON lot.LotId = i.LotId
JOIN dbo.Products p ON p.ProductId = i.ProductId
WHERE i.QuantityOnHand > 0 AND lot.ExpiryDate IS NOT NULL AND lot.ExpiryDate <= DATEADD(day, 14, @Today)
ORDER BY lot.ExpiryDate, p.SKU;

-- R7 purchasing and receiving overview
SELECT po.PurchaseId, po.SupplierNameSnapshot AS Supplier, po.Status AS PurchaseStatus, po.TotalAmount,
       CONVERT(datetime2(0), DATEADD(hour, 7, po.CreatedAt)) AS CreatedStoreTime,
       r.Status AS ReceivingStatus, CONVERT(datetime2(0), DATEADD(hour, 7, r.ConfirmedAt)) AS ConfirmedStoreTime,
       (SELECT COUNT(*) FROM dbo.PurchaseOrderDetails d WHERE d.PurchaseId = po.PurchaseId) AS Lines
FROM dbo.PurchaseOrders po
LEFT JOIN dbo.Receivings r ON r.PurchaseId = po.PurchaseId
ORDER BY po.CreatedAt;
GO
