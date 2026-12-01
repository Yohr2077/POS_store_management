using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Backend.Tests.Data;

public sealed class AppDbContextModelTests
{
    [Fact]
    public void UserAndEmployeeHaveGuidKeysMappedToUniqueidentifier()
    {
        using var dbContext = CreateContext();

        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var employee = dbContext.Model.FindEntityType(typeof(Employee))!;
        var role = dbContext.Model.FindEntityType(typeof(Role))!;

        Assert.Equal("Users", user.GetTableName());
        Assert.Equal("Employees", employee.GetTableName());
        Assert.Equal("Roles", role.GetTableName());
        AssertGuidColumn(user, nameof(User.UserId));
        AssertGuidColumn(user, nameof(User.EmployeeId));
        AssertGuidColumn(user, nameof(User.RoleId));
        AssertGuidColumn(employee, nameof(Employee.EmployeeId));
        AssertGuidColumn(role, nameof(Role.RoleId));
        Assert.Equal(typeof(Guid), user.FindPrimaryKey()!.Properties.Single().ClrType);
        Assert.Equal(typeof(Guid), employee.FindPrimaryKey()!.Properties.Single().ClrType);
        Assert.Equal(typeof(Guid), role.FindPrimaryKey()!.Properties.Single().ClrType);
    }

    [Fact]
    public void UserEmployeeRelationshipIsRequiredUniqueAndDoesNotCascadeDelete()
    {
        using var dbContext = CreateContext();

        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var foreignKey = user.GetForeignKeys().Single(foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Employee));

        Assert.Equal(typeof(Employee), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(User.EmployeeId), Assert.Single(foreignKey.Properties).Name);
        Assert.True(foreignKey.IsRequired);
        Assert.True(foreignKey.IsUnique);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void UserRoleRelationshipIsRequiredManyToOneAndDoesNotCascadeDelete()
    {
        using var dbContext = CreateContext();

        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var role = dbContext.Model.FindEntityType(typeof(Role))!;
        var foreignKey = user.GetForeignKeys().Single(foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Role));
        var roleId = user.FindProperty(nameof(User.RoleId))!;

        Assert.Equal(nameof(User.RoleId), Assert.Single(foreignKey.Properties).Name);
        Assert.Equal(nameof(Role.RoleId), Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.Equal("uniqueidentifier", roleId.GetColumnType());
        Assert.False(roleId.IsNullable);
        Assert.True(foreignKey.IsRequired);
        Assert.False(foreignKey.IsUnique);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
        Assert.Equal(typeof(User), Assert.Single(role.GetNavigations()
            .Where(navigation => navigation.IsCollection)
            .Select(navigation => navigation.TargetEntityType.ClrType)));
    }

    [Fact]
    public void EmailAndEmployeeForeignKeyHaveUniqueIndexes()
    {
        using var dbContext = CreateContext();

        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var emailIndex = user.GetIndexes().Single(index =>
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(User.Email)]));
        var employeeIndex = user.GetIndexes().Single(index =>
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(User.EmployeeId)]));

        Assert.True(emailIndex.IsUnique);
        Assert.True(employeeIndex.IsUnique);
        Assert.Equal("IX_Users_Email", emailIndex.GetDatabaseName());
        Assert.Equal("IX_Users_EmployeeId", employeeIndex.GetDatabaseName());
        Assert.False(user.FindProperty(nameof(User.Email))!.IsNullable);
        Assert.False(user.FindProperty(nameof(User.PasswordHash))!.IsNullable);
        Assert.False(user.FindProperty(nameof(User.IsActive))!.IsNullable);
        var email = user.FindProperty(nameof(User.Email))!;
        var passwordHash = user.FindProperty(nameof(User.PasswordHash))!;
        Assert.Equal("nvarchar(254)", email.GetColumnType());
        Assert.Equal(254, email.GetMaxLength());
        Assert.False(email.IsNullable);
        var designTimeModel = dbContext.GetService<IDesignTimeModel>().Model;
        var designTimeUser = designTimeModel.FindEntityType(typeof(User))!;
        Assert.Null(designTimeModel.GetCollation());
        Assert.Equal(
            "SQL_Latin1_General_CP1_CI_AS",
            designTimeUser.FindProperty(nameof(User.Email))!.GetCollation());
        Assert.Equal("nvarchar(512)", passwordHash.GetColumnType());
        Assert.Equal(512, passwordHash.GetMaxLength());
        Assert.False(passwordHash.IsNullable);
    }

    [Fact]
    public void RoleColumnsAndIndexesMatchTheApprovedSchema()
    {
        using var dbContext = CreateContext();

        var role = dbContext.Model.FindEntityType(typeof(Role))!;
        AssertColumn(role, nameof(Role.RoleCode), "nvarchar(50)", 50, nullable: false);
        AssertColumn(role, nameof(Role.RoleName), "nvarchar(100)", 100, nullable: false);
        AssertColumn(role, nameof(Role.Description), "nvarchar(500)", 500, nullable: true);
        AssertColumn(role, nameof(Role.IsSystemRole), "bit", maxLength: null, nullable: false);
        AssertColumn(role, nameof(Role.IsActive), "bit", maxLength: null, nullable: false);

        var roleCodeIndex = Assert.Single(role.GetIndexes(), index =>
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Role.RoleCode)]));

        Assert.True(roleCodeIndex.IsUnique);
        Assert.Equal("IX_Roles_RoleCode", roleCodeIndex.GetDatabaseName());
    }

    [Fact]
    public void UserRoleIdHasARequiredNonUniqueIndexAndNoPermissionTablesExist()
    {
        using var dbContext = CreateContext();

        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var roleIndex = Assert.Single(user.GetIndexes(), index =>
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(User.RoleId)]));
        var tableNames = dbContext.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .OfType<string>()
            .ToArray();

        Assert.False(roleIndex.IsUnique);
        Assert.Equal("IX_Users_RoleId", roleIndex.GetDatabaseName());
        Assert.False(user.FindProperty(nameof(User.RoleId))!.IsNullable);
        Assert.DoesNotContain("Permissions", tableNames);
        Assert.DoesNotContain("UserRoles", tableNames);
        Assert.DoesNotContain("RolePermissions", tableNames);
    }

    [Fact]
    public void CatalogUnitAndExpiryFieldsMatchTheApprovedSchema()
    {
        using var dbContext = CreateContext();

        var category = dbContext.Model.FindEntityType(typeof(Category))!;
        var product = dbContext.Model.FindEntityType(typeof(Product))!;
        var requiresExpiryDate = category.FindProperty(
            nameof(Category.RequiresExpiryDate))!;
        var unitName = product.FindProperty(nameof(Product.UnitName))!;

        Assert.Equal("bit", requiresExpiryDate.GetColumnType());
        Assert.False(requiresExpiryDate.IsNullable);
        Assert.Equal(false, requiresExpiryDate.GetDefaultValue());
        AssertColumn(product, nameof(Product.UnitName), "nvarchar(50)", 50, nullable: false);
    }

    [Fact]
    public void LotModelHasCaseInsensitiveIdentityAndConsistentProductForeignKeys()
    {
        using var dbContext = CreateContext();

        var lot = dbContext.Model.FindEntityType(typeof(InventoryLot))!;
        var inventory = dbContext.Model.FindEntityType(typeof(Inventory))!;
        var receivingLine = dbContext.Model.FindEntityType(typeof(ReceivingLine))!;
        var movement = dbContext.Model.FindEntityType(typeof(StockMovement))!;
        var lotCode = dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(InventoryLot))!
            .FindProperty(nameof(InventoryLot.LotCode))!;
        var expiryDate = lot.FindProperty(nameof(InventoryLot.ExpiryDate))!;

        Assert.Equal("InventoryLots", lot.GetTableName());
        Assert.Equal("nvarchar(100)", lotCode.GetColumnType());
        Assert.Equal(100, lotCode.GetMaxLength());
        Assert.False(lotCode.IsNullable);
        Assert.Equal("SQL_Latin1_General_CP1_CI_AS", lotCode.GetCollation());
        Assert.Equal("date", expiryDate.GetColumnType());
        Assert.True(expiryDate.IsNullable);

        var lotIdentityIndex = Assert.Single(lot.GetIndexes(), index =>
            index.Properties.Select(property => property.Name)
                .SequenceEqual([
                    nameof(InventoryLot.ProductId),
                    nameof(InventoryLot.SupplierId),
                    nameof(InventoryLot.LotCode)]));
        Assert.True(lotIdentityIndex.IsUnique);
        Assert.Equal(
            "IX_InventoryLots_ProductId_SupplierId_LotCode",
            lotIdentityIndex.GetDatabaseName());

        AssertOptionalLotForeignKey(
            receivingLine,
            typeof(InventoryLot),
            nameof(ReceivingLine.LotId));
        AssertOptionalProductLotForeignKey(inventory, typeof(InventoryLot));
        AssertOptionalProductLotForeignKey(movement, typeof(InventoryLot));

        AssertFilteredUniqueIndex(
            receivingLine,
            "IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy",
            "[LotId] IS NULL");
        AssertFilteredUniqueIndex(
            receivingLine,
            "IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId",
            "[LotId] IS NOT NULL");
        AssertFilteredUniqueIndex(
            inventory,
            "IX_Inventory_ProductId_Legacy",
            "[LotId] IS NULL");
        AssertFilteredUniqueIndex(
            inventory,
            "IX_Inventory_LotId",
            "[LotId] IS NOT NULL");
        AssertFilteredUniqueIndex(
            movement,
            "IX_StockMovements_ReceivingId_ProductId_Legacy",
            "[LotId] IS NULL AND [ReceivingId] IS NOT NULL");
        AssertFilteredUniqueIndex(
            movement,
            "IX_StockMovements_ReceivingId_LotId",
            "[LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL");
    }

    [Fact]
    public void SupplierPaymentsAreAbsentFromTheTargetModel()
    {
        using var dbContext = CreateContext();

        var tableNames = dbContext.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .OfType<string>()
            .ToArray();
        var purchaseOrder = dbContext.Model.FindEntityType(typeof(PurchaseOrder))!;

        Assert.DoesNotContain("SupplierPayments", tableNames);
        Assert.DoesNotContain(
            purchaseOrder.GetNavigations(),
            navigation => navigation.Name == "Payments");
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=BaoMartModelTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        return new AppDbContext(options);
    }

    private static void AssertColumn(
        IEntityType entityType,
        string propertyName,
        string expectedColumnType,
        int? maxLength,
        bool nullable)
    {
        var property = entityType.FindProperty(propertyName)!;

        Assert.Equal(expectedColumnType, property.GetColumnType());
        Assert.Equal(maxLength, property.GetMaxLength());
        Assert.Equal(nullable, property.IsNullable);
    }

    private static void AssertGuidColumn(IEntityType entityType, string propertyName)
    {
        var property = entityType.FindProperty(propertyName)!;

        Assert.Equal(typeof(Guid), property.ClrType);
        Assert.Equal("uniqueidentifier", property.GetColumnType());
    }

    private static void AssertOptionalLotForeignKey(
        IEntityType dependentEntity,
        Type principalType,
        string foreignKeyProperty)
    {
        var foreignKey = Assert.Single(
            dependentEntity.GetForeignKeys(),
            candidate => candidate.PrincipalEntityType.ClrType == principalType);

        Assert.Equal(foreignKeyProperty, Assert.Single(foreignKey.Properties).Name);
        Assert.False(foreignKey.IsRequired);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    private static void AssertOptionalProductLotForeignKey(
        IEntityType dependentEntity,
        Type principalType)
    {
        var foreignKey = Assert.Single(
            dependentEntity.GetForeignKeys(),
            candidate => candidate.PrincipalEntityType.ClrType == principalType);

        Assert.Equal(
            new[] { "ProductId", "LotId" },
            foreignKey.Properties.Select(property => property.Name).ToArray());
        Assert.Equal(
            new[] { "ProductId", "LotId" },
            foreignKey.PrincipalKey.Properties.Select(property => property.Name).ToArray());
        Assert.False(foreignKey.IsRequired);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    private static void AssertFilteredUniqueIndex(
        IEntityType entityType,
        string databaseName,
        string filter)
    {
        var index = Assert.Single(
            entityType.GetIndexes(),
            candidate => candidate.GetDatabaseName() == databaseName);

        Assert.True(index.IsUnique);
        Assert.Equal(filter, index.GetFilter());
    }
}
