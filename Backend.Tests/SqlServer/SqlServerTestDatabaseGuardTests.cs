using Microsoft.Data.SqlClient;

namespace Backend.Tests.SqlServer;

/// <summary>Unit tests for the safety guard; they never open a connection.</summary>
public sealed class SqlServerTestDatabaseGuardTests
{
    [Theory]
    [InlineData("BaoMart")]
    [InlineData("baomart")]
    [InlineData("master")]
    [InlineData("tempdb")]
    [InlineData("BaoMartCopy")]
    [InlineData("")]
    public void RejectsNonTestDatabases(string database)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = database
        };

        Assert.Throws<InvalidOperationException>(() => SqlServerTestDatabase.Validate(builder));
    }

    [Fact]
    public void RejectsMultipleActiveResultSets()
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = "BaoMart_IntegrationTest",
            MultipleActiveResultSets = true
        };

        var exception = Assert.Throws<InvalidOperationException>(
            () => SqlServerTestDatabase.Validate(builder));
        Assert.Contains("savepoints", exception.Message);
    }

    [Fact]
    public void AcceptsADedicatedTestDatabase()
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = "BaoMart_IntegrationTest"
        };

        SqlServerTestDatabase.Validate(builder);
    }
}
