using System.Data.Common;
using Backend.Authorization;
using Backend.Data;
using Backend.DemoSeed;
using Backend.Models;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.DemoSeed;

/// <summary>
/// Offline tests of Backend.DemoSeed (docs/demo/DEMO_DATA.md section 11): the real Backend
/// services run on SQLite with the demo clock, then every invariant is checked.
/// </summary>
public sealed class DemoDataSeederTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    static DemoDataSeederTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task CreatesDemoDataThatPassesEveryCheck()
    {
        await using var fixture = await DemoFixture.CreateAsync();

        var result = await fixture.SeedAsync(Today);

        Assert.Equal(DemoSeedStatus.Seeded, result.Status);
        Assert.Equal(DemoCatalog.SalesOrderCount, result.Summary!.SalesOrders);
        Assert.Equal(result.Summary.SalesOrders, result.Summary.CashOrders + result.Summary.QrOrders);
        Assert.Equal(
            new[] { DemoCatalog.Cashier1Email, DemoCatalog.Cashier2Email, DemoCatalog.ManagerEmail }.Order(StringComparer.Ordinal),
            result.Summary.OrdersBySeller.Keys);
        await AssertAllChecksPassAsync(fixture, Today);
    }

    [Theory]
    [InlineData(2027, 1, 1)]
    [InlineData(2027, 6, 15)]
    [InlineData(2028, 2, 29)]
    public async Task DemoSituationsHoldForAnyRunDate(int year, int month, int day)
    {
        var today = new DateOnly(year, month, day);
        await using var fixture = await DemoFixture.CreateAsync();

        var result = await fixture.SeedAsync(today);

        Assert.Equal(DemoSeedStatus.Seeded, result.Status);
        await AssertAllChecksPassAsync(fixture, today);
    }

    [Fact]
    public async Task SameRunDateProducesTheSameSales()
    {
        await using var first = await DemoFixture.CreateAsync();
        await using var second = await DemoFixture.CreateAsync();

        var firstResult = await first.SeedAsync(Today);
        var secondResult = await second.SeedAsync(Today);

        Assert.Equal(firstResult.Summary!.Revenue, secondResult.Summary!.Revenue);
        Assert.Equal(firstResult.Summary.CashOrders, secondResult.Summary.CashOrders);
        Assert.Equal(firstResult.Summary.OrdersBySeller, secondResult.Summary.OrdersBySeller);
        Assert.Equal(await first.SalesFingerprintAsync(), await second.SalesFingerprintAsync());
    }

    [Fact]
    public async Task CreatesOneSignInPerRoleWithThePublishedPassword()
    {
        await using var fixture = await DemoFixture.CreateAsync();
        await fixture.SeedAsync(Today);

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = await db.Users.AsNoTracking().Include(user => user.Role).Include(user => user.Employee).ToListAsync();
        var hasher = new PasswordHasher<User>();
        foreach (var account in DemoCatalog.Accounts)
        {
            var user = Assert.Single(users, item => item.Email == account.Email);
            Assert.Equal(account.RoleCode, user.Role.RoleCode);
            Assert.True(user.IsActive);
            Assert.True(user.Employee.IsActive);
            Assert.Equal(account.FullName, user.Employee.FullName);
            Assert.Equal(
                PasswordVerificationResult.Success,
                hasher.VerifyHashedPassword(user, user.PasswordHash, DemoCatalog.DemoPassword));
        }

        var withoutAccount = await db.Employees.AsNoTracking()
            .Where(employee => employee.User == null)
            .ToListAsync();
        Assert.Equal(DemoCatalog.EmployeeWithoutAccount.FullName, Assert.Single(withoutAccount).FullName);
        Assert.True(Backend.Security.AccountCredentialPolicy.IsValidPassword(DemoCatalog.DemoPassword));
    }

    [Fact]
    public async Task RefusesASecondRunAndWritesNothing()
    {
        await using var fixture = await DemoFixture.CreateAsync();
        await fixture.SeedAsync(Today);
        var before = await fixture.CountRowsAsync();

        var result = await fixture.SeedAsync(Today);

        Assert.Equal(DemoSeedStatus.RefusedState, result.Status);
        Assert.Contains("not empty", result.Message);
        Assert.Equal(before, await fixture.CountRowsAsync());
    }

    [Theory]
    [InlineData("BaoMart")]
    [InlineData("baomartdemo")]
    [InlineData("BaoMart_DemoData_Test")]
    [InlineData("")]
    public async Task RefusesADatabaseThatIsNotADemoDatabase(string databaseName)
    {
        await using var fixture = await DemoFixture.CreateAsync();

        var result = await fixture.SeedAsync(Today, databaseName);

        Assert.Equal(DemoSeedStatus.RefusedDatabaseName, result.Status);
        Assert.Equal(0, await fixture.CountRowsAsync());
    }

    [Fact]
    public async Task RefusesWhenTheSystemRolesAreMissing()
    {
        await using var fixture = await DemoFixture.CreateAsync(addRoles: false);

        var result = await fixture.SeedAsync(Today);

        Assert.Equal(DemoSeedStatus.RefusedState, result.Status);
        Assert.Equal(0, await fixture.CountRowsAsync());
    }

    private static async Task AssertAllChecksPassAsync(DemoFixture fixture, DateOnly today)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var checks = await DemoDataVerifier.VerifyAsync(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            today);
        Assert.Equal(14, checks.Count);
        var failed = checks.Where(check => !check.Passed).Select(check => $"{check.Code} {check.Name}: {check.Detail}");
        Assert.Empty(failed);
    }

    private sealed class DemoFixture : IAsyncDisposable
    {
        private readonly SqliteConnection keeper;

        private DemoFixture(SqliteConnection keeper, ServiceProvider services)
        {
            this.keeper = keeper;
            Services = services;
        }

        public ServiceProvider Services { get; }

        public static async Task<DemoFixture> CreateAsync(bool addRoles = true)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"demo-seed-{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = 10
            }.ToString();
            var keeper = new SqliteConnection(connectionString);
            await keeper.OpenAsync();
            SqliteTestProvider.RegisterEmailCollation(keeper);

            var services = new ServiceCollection()
                .AddDemoSeed(options => options
                    .UseSqlite(connectionString)
                    .AddInterceptors(new EmailCollationInterceptor()))
                .BuildServiceProvider();
            await using (var scope = services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.EnsureCreatedAsync();
                if (addRoles)
                {
                    foreach (var code in DemoSeedGuard.RequiredRoleCodes)
                    {
                        db.Roles.Add(new Role
                        {
                            RoleId = Guid.NewGuid(),
                            RoleCode = code,
                            RoleName = code,
                            IsSystemRole = true,
                            IsActive = true
                        });
                    }

                    await db.SaveChangesAsync();
                }
            }

            return new DemoFixture(keeper, services);
        }

        public Task<DemoSeedResult> SeedAsync(DateOnly today, string databaseName = "BaoMartDemo") =>
            Services.GetRequiredService<DemoDataSeeder>().SeedAsync(databaseName, today);

        public async Task<int> CountRowsAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await db.Users.CountAsync()
                + await db.Employees.CountAsync()
                + await db.Categories.CountAsync()
                + await db.Suppliers.CountAsync()
                + await db.Products.CountAsync()
                + await db.PurchaseOrders.CountAsync()
                + await db.Receivings.CountAsync()
                + await db.InventoryLots.CountAsync()
                + await db.Inventory.CountAsync()
                + await db.StockMovements.CountAsync()
                + await db.SalesOrders.CountAsync()
                + await db.Payments.CountAsync();
        }

        /// <summary>Time, seller name, method, total and lines of every order (ids are random per run).</summary>
        public async Task<string[]> SalesFingerprintAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var employees = await db.Employees.AsNoTracking().ToDictionaryAsync(item => item.EmployeeId, item => item.FullName);
            var orders = await db.SalesOrders.AsNoTracking()
                .Include(order => order.Lines)
                .Include(order => order.Payment)
                .ToListAsync();
            return orders
                .OrderBy(order => order.CreatedAt)
                .Select(order => $"{order.CreatedAt:O}|{employees[order.EmployeeId]}|{order.Payment!.PaymentMethod}|{order.TotalAmount}|"
                    + string.Join(",", order.Lines.OrderBy(line => line.SkuSnapshot, StringComparer.Ordinal)
                        .Select(line => $"{line.SkuSnapshot}x{line.Quantity}")))
                .ToArray();
        }

        public async ValueTask DisposeAsync()
        {
            await Services.DisposeAsync();
            await keeper.DisposeAsync();
        }
    }

    private sealed class EmailCollationInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                SqliteTestProvider.RegisterEmailCollation(sqliteConnection);
            }
        }

        public override Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            ConnectionOpened(connection, eventData);
            return Task.CompletedTask;
        }
    }
}
