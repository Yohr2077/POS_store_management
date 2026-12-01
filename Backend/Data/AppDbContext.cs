using Microsoft.EntityFrameworkCore;
using Backend.Models;

namespace Backend.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderLine> PurchaseOrderDetails => Set<PurchaseOrderLine>();

    public DbSet<Receiving> Receivings => Set<Receiving>();

    public DbSet<ReceivingLine> ReceivingDetails => Set<ReceivingLine>();

    public DbSet<Inventory> Inventory => Set<Inventory>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();

    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();

    public DbSet<SalesOrderLineLot> SalesOrderLineLots => Set<SalesOrderLineLot>();

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(role => role.RoleId);
            entity.Property(role => role.RoleId)
                .HasColumnType("uniqueidentifier");
            entity.Property(role => role.RoleCode)
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(role => role.RoleName)
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(role => role.Description)
                .HasColumnType("nvarchar(500)")
                .HasMaxLength(500);
            entity.Property(role => role.IsSystemRole)
                .HasColumnType("bit")
                .IsRequired();
            entity.Property(role => role.IsActive)
                .HasColumnType("bit")
                .IsRequired();

            entity.HasIndex(role => role.RoleCode)
                .IsUnique()
                .HasDatabaseName("IX_Roles_RoleCode");
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("Employees");
            entity.HasKey(employee => employee.EmployeeId);
            entity.Property(employee => employee.EmployeeId)
                .HasColumnType("uniqueidentifier");
            entity.Property(employee => employee.FullName)
                .HasColumnType("nvarchar(150)")
                .HasMaxLength(150);
            entity.Property(employee => employee.PhoneNumber)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20);
            entity.Property(employee => employee.IsActive)
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(category => category.CategoryId);
            entity.Property(category => category.CategoryId)
                .HasColumnType("uniqueidentifier");
            entity.Property(category => category.Name)
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(category => category.Description)
                .HasColumnType("nvarchar(500)")
                .HasMaxLength(500);
            entity.Property(category => category.IsActive)
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();
            entity.Property(category => category.RequiresExpiryDate)
                .HasColumnType("bit")
                .HasDefaultValue(false)
                .IsRequired();

            entity.HasIndex(category => category.Name)
                .IsUnique()
                .HasDatabaseName("IX_Categories_Name");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.ProductId);
            entity.Property(product => product.ProductId)
                .HasColumnType("uniqueidentifier");
            entity.Property(product => product.CategoryId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(product => product.Sku)
                .HasColumnName("SKU")
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(product => product.Barcode)
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100);
            entity.Property(product => product.Name)
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(product => product.Description)
                .HasColumnType("nvarchar(500)")
                .HasMaxLength(500);
            entity.Property(product => product.SellingPrice)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(product => product.UnitName)
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(product => product.IsActive)
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();

            entity.HasIndex(product => product.Sku)
                .IsUnique()
                .HasDatabaseName("IX_Products_SKU");
            entity.HasIndex(product => product.Barcode)
                .IsUnique()
                .HasFilter("[Barcode] IS NOT NULL")
                .HasDatabaseName("IX_Products_Barcode");
            entity.HasIndex(product => product.CategoryId)
                .HasDatabaseName("IX_Products_CategoryId");
            entity.HasOne(product => product.Category)
                .WithMany(category => category.Products)
                .HasForeignKey(product => product.CategoryId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<InventoryLot>(entity =>
        {
            entity.ToTable("InventoryLots");
            entity.HasKey(lot => lot.LotId);
            entity.Property(lot => lot.LotId)
                .HasColumnType("uniqueidentifier");
            entity.Property(lot => lot.ProductId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(lot => lot.SupplierId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(lot => lot.LotCode)
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .UseCollation("SQL_Latin1_General_CP1_CI_AS")
                .IsRequired();
            entity.Property(lot => lot.ExpiryDate)
                .HasColumnType("date");
            entity.Property(lot => lot.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            entity.HasAlternateKey(lot => new { lot.ProductId, lot.LotId })
                .HasName("AK_InventoryLots_ProductId_LotId");
            entity.HasIndex(lot => new { lot.ProductId, lot.SupplierId, lot.LotCode })
                .IsUnique()
                .HasDatabaseName("IX_InventoryLots_ProductId_SupplierId_LotCode");
            entity.HasIndex(lot => lot.ProductId)
                .HasDatabaseName("IX_InventoryLots_ProductId");
            entity.HasIndex(lot => lot.SupplierId)
                .HasDatabaseName("IX_InventoryLots_SupplierId");
            entity.HasIndex(lot => lot.ExpiryDate)
                .HasDatabaseName("IX_InventoryLots_ExpiryDate");
            entity.HasOne(lot => lot.Product)
                .WithMany(product => product.InventoryLots)
                .HasForeignKey(lot => lot.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(lot => lot.Supplier)
                .WithMany(supplier => supplier.InventoryLots)
                .HasForeignKey(lot => lot.SupplierId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");
            entity.HasKey(supplier => supplier.SupplierId);
            entity.Property(supplier => supplier.SupplierId)
                .HasColumnType("uniqueidentifier");
            entity.Property(supplier => supplier.Name)
                .HasColumnType("nvarchar(150)")
                .HasMaxLength(150)
                .IsRequired();
            entity.Property(supplier => supplier.ContactName)
                .HasColumnType("nvarchar(150)")
                .HasMaxLength(150);
            entity.Property(supplier => supplier.PhoneNumber)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20);
            entity.Property(supplier => supplier.Email)
                .HasColumnType("nvarchar(254)")
                .HasMaxLength(254);
            entity.Property(supplier => supplier.Address)
                .HasColumnType("nvarchar(300)")
                .HasMaxLength(300);
            entity.Property(supplier => supplier.IsActive)
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();

            entity.HasIndex(supplier => supplier.Name)
                .IsUnique()
                .HasDatabaseName("IX_Suppliers_Name");
        });

        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable("PurchaseOrders", table =>
                table.HasCheckConstraint(
                    "CK_PurchaseOrders_Status",
                    "[Status] IN ('DRAFT', 'RECEIVED', 'CANCELLED')"));
            entity.HasKey(purchase => purchase.PurchaseId);
            entity.Property(purchase => purchase.PurchaseId)
                .HasColumnType("uniqueidentifier");
            entity.Property(purchase => purchase.SupplierId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(purchase => purchase.SupplierNameSnapshot)
                .HasColumnType("nvarchar(150)")
                .HasMaxLength(150)
                .IsRequired();
            entity.Property(purchase => purchase.Status)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(purchase => purchase.TotalAmount)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(purchase => purchase.CreatedBy)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(purchase => purchase.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();
            entity.Property(purchase => purchase.Version)
                .HasColumnType("uniqueidentifier")
                .IsConcurrencyToken()
                .IsRequired();

            entity.HasIndex(purchase => purchase.SupplierId)
                .HasDatabaseName("IX_PurchaseOrders_SupplierId");
            entity.HasIndex(purchase => new { purchase.Status, purchase.CreatedAt })
                .HasDatabaseName("IX_PurchaseOrders_Status_CreatedAt");
            entity.HasOne(purchase => purchase.Supplier)
                .WithMany()
                .HasForeignKey(purchase => purchase.SupplierId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(purchase => purchase.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<PurchaseOrderLine>(entity =>
        {
            entity.ToTable("PurchaseOrderDetails", table =>
            {
                table.HasCheckConstraint(
                    "CK_PurchaseOrderDetails_OrderedQuantity_Positive",
                    "[OrderedQuantity] > 0");
                table.HasCheckConstraint(
                    "CK_PurchaseOrderDetails_UnitCost_NonNegative",
                    "[UnitCost] >= 0");
            });
            entity.HasKey(line => line.PurchaseLineId);
            entity.Property(line => line.PurchaseLineId)
                .HasColumnType("uniqueidentifier");
            entity.Property(line => line.PurchaseId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.ProductId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.ProductNameSnapshot)
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(line => line.SkuSnapshot)
                .HasColumnName("SKUSnapshot")
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(line => line.OrderedQuantity)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();
            entity.Property(line => line.UnitCost)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(line => line.LineTotal)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();

            entity.HasIndex(line => new { line.PurchaseId, line.ProductId })
                .IsUnique()
                .HasDatabaseName("IX_PurchaseOrderDetails_PurchaseId_ProductId");
            entity.HasIndex(line => line.ProductId)
                .HasDatabaseName("IX_PurchaseOrderDetails_ProductId");
            entity.HasOne(line => line.PurchaseOrder)
                .WithMany(purchase => purchase.Lines)
                .HasForeignKey(line => line.PurchaseId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(line => line.Product)
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Receiving>(entity =>
        {
            entity.ToTable("Receivings", table =>
                table.HasCheckConstraint(
                    "CK_Receivings_Status",
                    "[Status] IN ('DRAFT', 'CONFIRMED', 'CANCELLED')"));
            entity.HasKey(receiving => receiving.ReceivingId);
            entity.Property(receiving => receiving.ReceivingId)
                .HasColumnType("uniqueidentifier");
            entity.Property(receiving => receiving.PurchaseId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(receiving => receiving.Status)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(receiving => receiving.CreatedBy)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(receiving => receiving.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();
            entity.Property(receiving => receiving.ConfirmedBy)
                .HasColumnType("uniqueidentifier");
            entity.Property(receiving => receiving.ConfirmedAt)
                .HasColumnType("datetime2");
            entity.Property(receiving => receiving.Version)
                .HasColumnType("uniqueidentifier")
                .IsConcurrencyToken()
                .IsRequired();

            entity.HasIndex(receiving => receiving.PurchaseId)
                .IsUnique()
                .HasFilter("[Status] <> 'CANCELLED'")
                .HasDatabaseName("IX_Receivings_PurchaseId");
            // Unfiltered lookup index: queries by PurchaseId (Include Receivings) cannot use
            // the filtered unique index above, so without this they scan Receivings and, under
            // Serializable, hold a range lock over the whole table.
            entity.HasIndex(receiving => receiving.PurchaseId, "IX_Receivings_PurchaseId_AllStatuses");
            entity.HasIndex(receiving => new { receiving.Status, receiving.CreatedAt })
                .HasDatabaseName("IX_Receivings_Status_CreatedAt");
            entity.HasOne(receiving => receiving.PurchaseOrder)
                .WithMany(purchase => purchase.Receivings)
                .HasForeignKey(receiving => receiving.PurchaseId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(receiving => receiving.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(receiving => receiving.ConfirmedBy)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ReceivingLine>(entity =>
        {
            entity.ToTable("ReceivingDetails", table =>
                table.HasCheckConstraint(
                    "CK_ReceivingDetails_ReceivedQuantity_NonNegative",
                    "[ReceivedQuantity] >= 0"));
            entity.HasKey(line => line.ReceivingLineId);
            entity.Property(line => line.ReceivingLineId)
                .HasColumnType("uniqueidentifier");
            entity.Property(line => line.ReceivingId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.PurchaseLineId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.LotId)
                .HasColumnType("uniqueidentifier");
            entity.Property(line => line.ReceivedQuantity)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();

            entity.HasIndex(line => new { line.ReceivingId, line.PurchaseLineId })
                .IsUnique()
                .HasFilter("[LotId] IS NULL")
                .HasDatabaseName("IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy");
            entity.HasIndex(line => new
                {
                    line.ReceivingId,
                    line.PurchaseLineId,
                    line.LotId
                })
                .IsUnique()
                .HasFilter("[LotId] IS NOT NULL")
                .HasDatabaseName("IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId");
            entity.HasIndex(line => line.LotId)
                .HasDatabaseName("IX_ReceivingDetails_LotId");
            // Unfiltered lookup index for Include(receiving => receiving.Lines); the unique
            // indexes above are filtered on LotId and cannot serve WHERE ReceivingId = @id.
            entity.HasIndex(line => line.ReceivingId)
                .HasDatabaseName("IX_ReceivingDetails_ReceivingId");
            entity.HasOne(line => line.InventoryLot)
                .WithMany(lot => lot.ReceivingLines)
                .HasForeignKey(line => line.LotId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(line => line.Receiving)
                .WithMany(receiving => receiving.Lines)
                .HasForeignKey(line => line.ReceivingId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(line => line.PurchaseOrderLine)
                .WithMany(purchaseLine => purchaseLine.ReceivingLines)
                .HasForeignKey(line => line.PurchaseLineId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Inventory>(entity =>
        {
            entity.ToTable("Inventory", table =>
                table.HasCheckConstraint(
                    "CK_Inventory_QuantityOnHand_NonNegative",
                    "[QuantityOnHand] >= 0"));
            entity.HasKey(inventory => inventory.InventoryId);
            entity.Property(inventory => inventory.InventoryId)
                .HasColumnType("uniqueidentifier");
            entity.Property(inventory => inventory.ProductId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(inventory => inventory.LotId)
                .HasColumnType("uniqueidentifier");
            entity.Property(inventory => inventory.QuantityOnHand)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();
            entity.Property(inventory => inventory.UpdatedAt)
                .HasColumnType("datetime2")
                .IsRequired();
            entity.Property(inventory => inventory.Version)
                .HasColumnType("uniqueidentifier")
                .IsConcurrencyToken()
                .IsRequired();

            entity.HasIndex(inventory => inventory.ProductId)
                .IsUnique()
                .HasFilter("[LotId] IS NULL")
                .HasDatabaseName("IX_Inventory_ProductId_Legacy");
            entity.HasIndex(inventory => inventory.LotId)
                .IsUnique()
                .HasFilter("[LotId] IS NOT NULL")
                .HasDatabaseName("IX_Inventory_LotId");
            entity.HasIndex(inventory => new { inventory.ProductId, inventory.LotId })
                .HasFilter("[LotId] IS NOT NULL")
                .HasDatabaseName("IX_Inventory_ProductId_LotId");
            entity.HasOne(inventory => inventory.Product)
                .WithMany()
                .HasForeignKey(inventory => inventory.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(inventory => inventory.InventoryLot)
                .WithMany(lot => lot.Inventories)
                .HasForeignKey(inventory => new { inventory.ProductId, inventory.LotId })
                .HasPrincipalKey(lot => new { lot.ProductId, lot.LotId })
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("StockMovements", table =>
            {
                table.HasCheckConstraint(
                    "CK_StockMovements_QuantityChange_Positive",
                    "[QuantityChange] > 0");
                // RECEIPT references exactly one Receiving, SALE exactly one SalesOrder;
                // any other MovementType is rejected.
                table.HasCheckConstraint(
                    "CK_StockMovements_MovementType_Source",
                    "([MovementType] = 'RECEIPT' AND [ReceivingId] IS NOT NULL AND [SalesOrderId] IS NULL) "
                    + "OR ([MovementType] = 'SALE' AND [ReceivingId] IS NULL AND [SalesOrderId] IS NOT NULL)");
            });
            entity.HasKey(movement => movement.StockMovementId);
            entity.Property(movement => movement.StockMovementId)
                .HasColumnType("uniqueidentifier");
            entity.Property(movement => movement.ProductId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(movement => movement.MovementType)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(movement => movement.ReceivingId)
                .HasColumnType("uniqueidentifier");
            entity.Property(movement => movement.SalesOrderId)
                .HasColumnType("uniqueidentifier");
            entity.Property(movement => movement.LotId)
                .HasColumnType("uniqueidentifier");
            entity.Property(movement => movement.QuantityChange)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();
            entity.Property(movement => movement.CreatedBy)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(movement => movement.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            // RECEIPT uniqueness. The filters include ReceivingId IS NOT NULL because SALE
            // rows have a NULL ReceivingId and SQL Server treats NULLs as equal in unique
            // indexes; without it two sales of the same lot would collide.
            entity.HasIndex(movement => new { movement.ReceivingId, movement.ProductId })
                .IsUnique()
                .HasFilter("[LotId] IS NULL AND [ReceivingId] IS NOT NULL")
                .HasDatabaseName("IX_StockMovements_ReceivingId_ProductId_Legacy");
            entity.HasIndex(movement => new { movement.ReceivingId, movement.LotId })
                .IsUnique()
                .HasFilter("[LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL")
                .HasDatabaseName("IX_StockMovements_ReceivingId_LotId");
            // SALE uniqueness: one movement per order and lot (a lot belongs to one
            // product and an order has one line per product).
            entity.HasIndex(movement => new { movement.SalesOrderId, movement.LotId })
                .IsUnique()
                .HasFilter("[SalesOrderId] IS NOT NULL AND [LotId] IS NOT NULL")
                .HasDatabaseName("IX_StockMovements_SalesOrderId_LotId");
            // Unfiltered lookup index for movements of an order.
            entity.HasIndex(movement => movement.SalesOrderId)
                .HasDatabaseName("IX_StockMovements_SalesOrderId");
            // Unfiltered lookup index for the duplicate-movement check by ReceivingId; the
            // unique indexes on ReceivingId are filtered on LotId.
            entity.HasIndex(movement => movement.ReceivingId)
                .HasDatabaseName("IX_StockMovements_ReceivingId");
            entity.HasIndex(movement => new { movement.ProductId, movement.CreatedAt })
                .HasDatabaseName("IX_StockMovements_ProductId_CreatedAt");
            entity.HasIndex(movement => new { movement.ProductId, movement.LotId })
                .HasFilter("[LotId] IS NOT NULL")
                .HasDatabaseName("IX_StockMovements_ProductId_LotId");
            entity.HasOne(movement => movement.Product)
                .WithMany()
                .HasForeignKey(movement => movement.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(movement => movement.Receiving)
                .WithMany()
                .HasForeignKey(movement => movement.ReceivingId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(movement => movement.SalesOrder)
                .WithMany()
                .HasForeignKey(movement => movement.SalesOrderId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(movement => movement.InventoryLot)
                .WithMany(lot => lot.StockMovements)
                .HasForeignKey(movement => new { movement.ProductId, movement.LotId })
                .HasPrincipalKey(lot => new { lot.ProductId, lot.LotId })
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(movement => movement.CreatedBy)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SalesOrder>(entity =>
        {
            entity.ToTable("SalesOrders", table =>
            {
                table.HasCheckConstraint(
                    "CK_SalesOrders_Status",
                    "[Status] IN ('COMPLETED')");
                table.HasCheckConstraint(
                    "CK_SalesOrders_Subtotal_NonNegative",
                    "[Subtotal] >= 0");
                // MVP has no discount, tax or fee.
                table.HasCheckConstraint(
                    "CK_SalesOrders_TotalAmount_EqualsSubtotal",
                    "[TotalAmount] = [Subtotal]");
            });
            entity.HasKey(order => order.SalesOrderId);
            entity.Property(order => order.SalesOrderId)
                .HasColumnType("uniqueidentifier");
            entity.Property(order => order.OrderCode)
                .HasColumnType("nvarchar(40)")
                .HasMaxLength(40)
                .IsRequired();
            entity.Property(order => order.EmployeeId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(order => order.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();
            entity.Property(order => order.Subtotal)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(order => order.TotalAmount)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(order => order.Status)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20)
                .IsRequired();

            entity.HasIndex(order => order.OrderCode)
                .IsUnique()
                .HasDatabaseName("IX_SalesOrders_OrderCode");
            entity.HasIndex(order => order.CreatedAt)
                .HasDatabaseName("IX_SalesOrders_CreatedAt");
            entity.HasIndex(order => order.EmployeeId)
                .HasDatabaseName("IX_SalesOrders_EmployeeId");
            entity.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(order => order.EmployeeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SalesOrderLine>(entity =>
        {
            entity.ToTable("SalesOrderLines", table =>
            {
                table.HasCheckConstraint(
                    "CK_SalesOrderLines_Quantity_Positive",
                    "[Quantity] > 0");
                table.HasCheckConstraint(
                    "CK_SalesOrderLines_UnitPrice_NonNegative",
                    "[UnitPrice] >= 0");
                table.HasCheckConstraint(
                    "CK_SalesOrderLines_LineTotal_NonNegative",
                    "[LineTotal] >= 0");
            });
            entity.HasKey(line => line.SalesOrderLineId);
            entity.Property(line => line.SalesOrderLineId)
                .HasColumnType("uniqueidentifier");
            entity.Property(line => line.SalesOrderId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.ProductId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(line => line.SkuSnapshot)
                .HasColumnName("SKUSnapshot")
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(line => line.ProductNameSnapshot)
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(line => line.UnitNameSnapshot)
                .HasColumnType("nvarchar(50)")
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(line => line.Quantity)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();
            entity.Property(line => line.UnitPrice)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(line => line.LineTotal)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();

            // One line per product: the cart merges quantities of the same product, and
            // FEFO allocation is per line.
            entity.HasIndex(line => new { line.SalesOrderId, line.ProductId })
                .IsUnique()
                .HasDatabaseName("IX_SalesOrderLines_SalesOrderId_ProductId");
            entity.HasIndex(line => line.ProductId)
                .HasDatabaseName("IX_SalesOrderLines_ProductId");
            entity.HasOne(line => line.SalesOrder)
                .WithMany(order => order.Lines)
                .HasForeignKey(line => line.SalesOrderId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(line => line.Product)
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SalesOrderLineLot>(entity =>
        {
            entity.ToTable("SalesOrderLineLots", table =>
                table.HasCheckConstraint(
                    "CK_SalesOrderLineLots_Quantity_Positive",
                    "[Quantity] > 0"));
            entity.HasKey(allocation => allocation.SalesOrderLineLotId);
            entity.Property(allocation => allocation.SalesOrderLineLotId)
                .HasColumnType("uniqueidentifier");
            entity.Property(allocation => allocation.SalesOrderLineId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(allocation => allocation.LotId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(allocation => allocation.Quantity)
                .HasColumnType("decimal(18,3)")
                .HasPrecision(18, 3)
                .IsRequired();

            entity.HasIndex(allocation => new { allocation.SalesOrderLineId, allocation.LotId })
                .IsUnique()
                .HasDatabaseName("IX_SalesOrderLineLots_SalesOrderLineId_LotId");
            entity.HasIndex(allocation => allocation.LotId)
                .HasDatabaseName("IX_SalesOrderLineLots_LotId");
            entity.HasOne(allocation => allocation.SalesOrderLine)
                .WithMany(line => line.LotAllocations)
                .HasForeignKey(allocation => allocation.SalesOrderLineId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(allocation => allocation.InventoryLot)
                .WithMany()
                .HasForeignKey(allocation => allocation.LotId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint(
                    "CK_Payments_PaymentMethod",
                    "[PaymentMethod] IN ('CASH', 'QR')");
                table.HasCheckConstraint(
                    "CK_Payments_Amount_Positive",
                    "[Amount] > 0");
            });
            entity.HasKey(payment => payment.PaymentId);
            entity.Property(payment => payment.PaymentId)
                .HasColumnType("uniqueidentifier");
            entity.Property(payment => payment.SalesOrderId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(payment => payment.PaymentMethod)
                .HasColumnType("nvarchar(20)")
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(payment => payment.Amount)
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .IsRequired();
            entity.Property(payment => payment.PaidAt)
                .HasColumnType("datetime2")
                .IsRequired();
            entity.Property(payment => payment.ConfirmedByEmployeeId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();

            // One payment per order.
            entity.HasIndex(payment => payment.SalesOrderId)
                .IsUnique()
                .HasDatabaseName("IX_Payments_SalesOrderId");
            entity.HasIndex(payment => payment.ConfirmedByEmployeeId)
                .HasDatabaseName("IX_Payments_ConfirmedByEmployeeId");
            entity.HasOne(payment => payment.SalesOrder)
                .WithOne(order => order.Payment)
                .HasForeignKey<Payment>(payment => payment.SalesOrderId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(payment => payment.ConfirmedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.UserId);
            entity.Property(user => user.UserId)
                .HasColumnType("uniqueidentifier");
            entity.Property(user => user.EmployeeId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(user => user.RoleId)
                .HasColumnType("uniqueidentifier")
                .IsRequired();
            entity.Property(user => user.Email)
                .HasColumnType("nvarchar(254)")
                .HasMaxLength(254)
                .UseCollation("SQL_Latin1_General_CP1_CI_AS")
                .IsRequired();
            entity.Property(user => user.PasswordHash)
                .HasMaxLength(512)
                .IsRequired();
            entity.Property(user => user.IsActive)
                .IsRequired();

            entity.HasIndex(user => user.Email)
                .IsUnique()
                .HasDatabaseName("IX_Users_Email");
            entity.HasIndex(user => user.EmployeeId)
                .IsUnique()
                .HasDatabaseName("IX_Users_EmployeeId");
            entity.HasIndex(user => user.RoleId)
                .HasDatabaseName("IX_Users_RoleId");

            entity.HasOne(user => user.Employee)
                .WithOne(employee => employee.User)
                .HasForeignKey<User>(user => user.EmployeeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(user => user.Role)
                .WithMany(role => role.Users)
                .HasForeignKey(user => user.RoleId)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}
