using Backend.Data.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Backend.Tests.Data;

/// <summary>
/// Task 2C-06C: structure of the RemoveSupplierPayments migration after the 51003 guard
/// fix. These tests inspect migration operations only; SQL semantics are covered by the
/// opt-in SQL Server tests in RemoveSupplierPaymentsGuardSqlServerTests.
/// </summary>
public sealed class RemoveSupplierPaymentsMigrationTests
{
    private static string GuardSql =>
        Assert.IsType<SqlOperation>(new RemoveSupplierPayments().UpOperations[0]).Sql;

    [Fact]
    public void UpRunsTheGuardThenDropsOnlySupplierPayments()
    {
        var operations = new RemoveSupplierPayments().UpOperations;

        Assert.Equal(2, operations.Count);
        Assert.IsType<SqlOperation>(operations[0]);
        var drop = Assert.IsType<DropTableOperation>(operations[1]);
        Assert.Equal("SupplierPayments", drop.Name);
    }

    [Fact]
    public void AllFourGuardsRemainInOrder()
    {
        var sql = GuardSql;
        var positions = new[] { "THROW 51000", "THROW 51001", "THROW 51002", "THROW 51003" }
            .Select(marker => sql.IndexOf(marker, StringComparison.Ordinal))
            .ToArray();

        Assert.All(positions, position => Assert.True(position >= 0));
        Assert.Equal(positions.Order().ToArray(), positions);
        Assert.Contains("WITH (TABLOCKX, HOLDLOCK)", sql);
        Assert.Contains("FROM sys.foreign_keys AS fk", sql);
        Assert.Contains("fk.referenced_object_id = OBJECT_ID(N'dbo.SupplierPayments')", sql);
    }

    [Fact]
    public void DependencyGuardExcludesOnlyConstraintsAndComputedColumnsOfTheTable()
    {
        var sql = GuardSql;

        Assert.Contains("FROM sys.sql_expression_dependencies AS dependency", sql);
        Assert.Contains("dependency.referenced_id = @SupplierPaymentsObjectId", sql);
        Assert.Contains("dependency.referenced_entity_name = N'SupplierPayments'", sql);

        Assert.Contains("FROM sys.check_constraints AS owned_check", sql);
        Assert.Contains("owned_check.parent_object_id = @SupplierPaymentsObjectId", sql);
        Assert.Contains("FROM sys.default_constraints AS owned_default", sql);
        Assert.Contains("owned_default.parent_object_id = @SupplierPaymentsObjectId", sql);
        Assert.Contains("FROM sys.computed_columns AS owned_column", sql);
        Assert.Contains("dependency.referencing_minor_id > 0", sql);
        Assert.Equal(3, CountOccurrences(sql, "dependency.referencing_class = 1"));
        Assert.Equal(3, CountOccurrences(sql, "AND NOT ("));

        // Triggers, views and other modules are never excluded.
        Assert.DoesNotContain("sys.triggers", sql);
        Assert.DoesNotContain("sys.views", sql);
        Assert.DoesNotContain("sys.sql_modules", sql);
    }

    [Fact]
    public void DownStillRecreatesTheOriginalEmptyTable()
    {
        var operations = new RemoveSupplierPayments().DownOperations;

        Assert.Equal(3, operations.Count);
        var create = Assert.IsType<CreateTableOperation>(operations[0]);
        Assert.Equal("SupplierPayments", create.Name);
        Assert.Equal(
            new[] { "SupplierPaymentId", "PurchaseId", "Amount", "PaidAt", "PaymentMethod", "RecordedBy", "ReferenceCode" },
            create.Columns.Select(column => column.Name).ToArray());
        Assert.Equal("PK_SupplierPayments", create.PrimaryKey!.Name);
        var check = Assert.Single(create.CheckConstraints);
        Assert.Equal(("CK_SupplierPayments_Amount_Positive", "[Amount] > 0"), (check.Name, check.Sql));
        Assert.Equal(
            new[] { "FK_SupplierPayments_PurchaseOrders_PurchaseId", "FK_SupplierPayments_Users_RecordedBy" },
            create.ForeignKeys.Select(foreignKey => foreignKey.Name).ToArray());
        Assert.Equal(
            new[] { "IX_SupplierPayments_PurchaseId", "IX_SupplierPayments_RecordedBy" },
            operations.Skip(1).Cast<CreateIndexOperation>().Select(index => index.Name).ToArray());
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
