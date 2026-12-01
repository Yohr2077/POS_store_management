using Backend.Data.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Backend.Tests.SqlServer;

/// <summary>
/// Task 2C-06C: executes the exact RemoveSupplierPayments guard SQL on SQL Server against
/// a scratch dbo.SupplierPayments that each test creates inside a transaction which is
/// always rolled back. Requires the test database to be fully migrated (so the real
/// SupplierPayments table no longer exists). Skipped unless the SQL Server test database
/// is configured.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class RemoveSupplierPaymentsGuardSqlServerTests
{
    private const string ScratchTable = """
        CREATE TABLE dbo.SupplierPayments (
            SupplierPaymentId int NOT NULL CONSTRAINT PK_SupplierPayments PRIMARY KEY,
            Amount decimal(18, 2) NOT NULL CONSTRAINT CK_SupplierPayments_Amount_Positive CHECK ([Amount] > 0),
            PaymentMethod nvarchar(20) NOT NULL CONSTRAINT DF_SupplierPayments_PaymentMethod DEFAULT (N'CASH'),
            DoubleAmount AS ([Amount] * 2)
        );
        """;

    private static string GuardSql =>
        Assert.IsType<SqlOperation>(new RemoveSupplierPayments().UpOperations[0]).Sql;

    [SqlServerFact]
    public Task OwnCheckDefaultAndComputedColumnDoNotBlock() =>
        RunAsync(setup: [], expectedError: null);

    [SqlServerFact]
    public Task ExternalViewBlocksWith51003() =>
        RunAsync(
            ["CREATE VIEW dbo.SqlTestSupplierPaymentsView AS SELECT SupplierPaymentId FROM dbo.SupplierPayments;"],
            expectedError: 51003);

    [SqlServerFact]
    public Task ExternalProcedureBlocksWith51003() =>
        RunAsync(
            ["CREATE PROCEDURE dbo.SqlTestSupplierPaymentsProc AS SELECT COUNT(*) FROM dbo.SupplierPayments;"],
            expectedError: 51003);

    [SqlServerFact]
    public Task ExternalFunctionBlocksWith51003() =>
        RunAsync(
            ["CREATE FUNCTION dbo.SqlTestSupplierPaymentsCount() RETURNS int AS BEGIN RETURN (SELECT COUNT(*) FROM dbo.SupplierPayments); END;"],
            expectedError: 51003);

    [SqlServerFact]
    public Task TriggerOnAnotherTableBlocksWith51003() =>
        RunAsync(
            [
                "CREATE TABLE dbo.SqlTestTriggerHost (Id int NOT NULL PRIMARY KEY);",
                "CREATE TRIGGER dbo.SqlTestTriggerHostInsert ON dbo.SqlTestTriggerHost AFTER INSERT AS SELECT COUNT(*) FROM dbo.SupplierPayments;"
            ],
            expectedError: 51003);

    [SqlServerFact]
    public Task TriggerOnSupplierPaymentsThatReadsTheTableBlocksWith51003() =>
        RunAsync(
            ["CREATE TRIGGER dbo.SqlTestSupplierPaymentsInsert ON dbo.SupplierPayments AFTER INSERT AS SELECT COUNT(*) FROM dbo.SupplierPayments;"],
            expectedError: 51003);

    [SqlServerFact]
    public Task RowsStillBlockWith51001() =>
        RunAsync(
            ["INSERT INTO dbo.SupplierPayments (SupplierPaymentId, Amount) VALUES (1, 10);"],
            expectedError: 51001);

    [SqlServerFact]
    public Task IncomingForeignKeyStillBlocksWith51002() =>
        RunAsync(
            ["CREATE TABLE dbo.SqlTestSupplierPaymentChild (Id int NOT NULL PRIMARY KEY, SupplierPaymentId int NOT NULL REFERENCES dbo.SupplierPayments (SupplierPaymentId));"],
            expectedError: 51002);

    [SqlServerFact]
    public async Task MissingTableStillBlocksWith51000()
    {
        await using var connection = await OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            var error = await Assert.ThrowsAsync<SqlException>(
                () => ExecuteAsync(connection, transaction, GuardSql));
            Assert.Equal(51000, error.Number);
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private static async Task RunAsync(string[] setup, int? expectedError)
    {
        await using var connection = await OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            await ExecuteAsync(connection, transaction, ScratchTable);
            foreach (var statement in setup)
            {
                await ExecuteAsync(connection, transaction, statement);
            }

            if (expectedError is int number)
            {
                var error = await Assert.ThrowsAsync<SqlException>(
                    () => ExecuteAsync(connection, transaction, GuardSql));
                Assert.Equal(number, error.Number);
            }
            else
            {
                await ExecuteAsync(connection, transaction, GuardSql);
            }
        }
        finally
        {
            if (transaction.Connection is not null)
            {
                await transaction.RollbackAsync();
            }
        }
    }

    private static async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(await SqlServerTestDatabase.GetConnectionStringAsync());
        await connection.OpenAsync();
        await using var probe = new SqlCommand(
            "SELECT CASE WHEN OBJECT_ID(N'dbo.SupplierPayments', N'U') IS NULL THEN 0 ELSE 1 END",
            connection);
        Assert.True(
            (int)(await probe.ExecuteScalarAsync())! == 0,
            "dbo.SupplierPayments already exists; the test database must be fully migrated.");
        return connection;
    }

    private static async Task ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync();
    }
}
